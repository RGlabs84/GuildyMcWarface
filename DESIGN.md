# GuildyMcWarface and the outposts: design

Written 2026-12-06. Status (2026-12-07): **part A is BUILT as TerroritySmellatory 0.7.0 and part B's capture side as
GuildyMcWarface 0.2.0, both local on branch `feature/capture-rule`, not published; no game client has run either yet.** What is
tested and what is not is in each mod's `STATUS.md`. Part A as built follows A-10 (the owner's answers) and A-11 (what the lead
decided while building), not the first draft in A-1 to A-9 where they differ. GuildyMcWarface 0.1.0 (part B without capture) is
published, server-smoked and run in the real client by the autotest (`DESIGN-CHECK.tsv`, still 0.1.0's). The folder was `Outposts` until the owner's "rename the
folder" (2026-12-06); it is `GuildyMcWarface` now.

**0.4.0 (2026-12-26): two-sides mode and war quests are part C, the season's points part D.**

Capturable outposts for the Blood Fury PvP server. Two pieces of work that ship together:

- **Part A, the capture rule:** a new rule in TerroritySmellatory (its 0.7.0). No art needed to build or test it.
- **Part B, the war-camp kit:** a new mod with the outpost's standard and eleven build pieces. Asset cards are in
  [art/ASSETS.md](art/ASSETS.md).

Each numbered claim (A1, B1 …) is a promise the finished work can be checked against (`design-check`).

## The owner's words

- "how fast, using your blender and unity skill, can we design campsite build pieces like tents and such? just an idea"
- "im thinking more like custom outpost pieces for blood hury"
- "Capturable outposts"
- "Yes, spec it" (to: admin-marked sites, hold the ground, a guild holds it, holders get what members get, a cooldown after
  each capture)
- "in from the start" (to: "a defender must be online", which the first draft had left out)
- "make sure the tents are both able to hold storage beds and player(s)" (after seeing the first shapes)
- "looks kinda rigid" (on the first textured look)
- "make the tent color take on build colors or a guild standard?" (after the loosened look)
- "Guild colour" (to: where a tent's colour should come from)
- "follow the whims of noods and stabby, but has to scream guild war" (2026-12-06, to: the mod's name; NoodlesMcDoodles and
  StabbyMcStabface are the pattern, so the kit is **GuildyMcWarface**, `wubarrk.guildymcwarface`)
- "GuildyMcWarface" (2026-12-06, the owner's reply in a side chat when shown it beside SiegeyMcSiegeface, WarryMcGuildface
  and ClashyMcClanface; relayed to the build session by the session "btw: Name choice discussion"). The name is confirmed
  by the owner, no longer only a reading of the line above.
- "make sure guilds is a dependant in the manifest, being that it depends on guild colors" (2026-12-06)
- "build the ui for the colors like asked, use 2 subs of opus high to finish the "missing"" (2026-12-06; B16.1 and B19)
- "dont forget with need a sweeeeet epic icon" and "use the 4070" (2026-12-06; the package icon, made with the local
  generator on the RTX 4070; candidates in `HexiumDist/icon-candidates/`)
- "4 but add in blue banner carrying invaders", then "4c, but all the waarriors look the same...", then "Use 4c3"
  (2026-12-06; the icon: the war camp under attack, five different warriors under a blue wolf banner. `HexiumDist/icon.png`)
- "make sure the background is transparent" (2026-12-06; the icon's white ground is cut away, `tools/icon-cutout.ps1`)
- "Keep jump lift" (2026-12-06, to: keep the watch platform's jump-lift ladder, or remodel it as a stair)
- "no i said early to make tranparent," / "rename the folder" / "radius 30m(configable) x1.25 hp and 20k hp" (2026-12-06,
  to the four things then open: the icon's white sticker rim, the folder's name, and my default numbers). Done as:
  the rim is cut away too (`icon-cutout.ps1 -Rim`); the folder is `GuildyMcWarface`; `OutpostRadius` defaults to 30 m and
  stays a synced setting; the standard's health defaults to 20000; and every other piece's default health multiplier is
  1.25 times what the first build had. That last one is MY READING of "x1.25 hp" (the other reading is "every piece 1.25
  times its vanilla piece", which would leave the gate weaker than the wall): say so if it is wrong. Costs were not
  mentioned and stay.
- "Approved" (2026-12-07, to: "Do the painted banner and painter panel on screenshot sheet A look right to you?"; the
  sheet is `evidence/client-run2-sheet-a.jpg`: the painter panel open on the standard, and one painted banner, quartered
  blue and gold with a wolf. Approved from those screenshots; the other patterns and emblems were not on the sheet.)
- "readme must be v3.1, manifest descript needs to be reviewed" (2026-12-07; the README is forged as v3.1 and the fold
  refuses one without both markers; the manifest's description was rewritten that day, 237 of 250 characters)
- "Yes, check badges" (2026-12-07, to fetching the README's badges from shields.io: 0 failed of 30)
- "no one care about the icon license, lets get this finished" (2026-12-07, to the release gate's open steps. The icon
  model's licence is the owner's to accept, and is accepted. "Finished" is taken as: fold the release zip and run what is
  left of the gate. It is NOT taken as the word to upload.)
- "push to 3, as wubarrk" (2026-12-07: the word to upload. Team Wubarrk on Thunderstore and Hexium, the GitHub release on
  the studio's RGlabs84 account.) Then, asked which way to go because Thunderstore has Guilds only up to 1.1.13 and would
  refuse a pin of 1.1.14: "Pin 1.1.13, push all 3". So the published manifest lists Smoothbrain-Guilds-1.1.13.
- "dont forget readme v3.1" (2026-12-06; `README.src.md` and `readme_gen.py`, forged to `HexiumDist/README.md`)
- "we never discussed how it gets captured..or anything else...ask as a series of questions" (2026-12-06). The sixteen
  answers are in "The owner's answers" below; where they differ from a claim written earlier, the answer wins.

## The owner's answers (2026-12-06, asked as a series; verbatim)

| # | Question | Answer |
|---|---|---|
| 1 | How is an outpost captured? | "Destroy, then hold" (break the standard to make the outpost neutral, then hold the ground until your standard goes up) |
| 2 | Who can take and hold an outpost? | "Anyone" (a guildless player takes and holds alone, as a guild of one) |
| 3 | How long must attackers hold? | "5 minutes" |
| 4 | When can a held outpost be attacked? | "A defender is online" |
| 5 | Who creates an outpost? | "Both" (admin-marked sites, and players founding one by building the standard) |
| 6 | What does holding give? | "Build and storage rights", "A holders-only buff", "A supply trickle", "Map shows the holder" (all four) |
| 7 | What happens to what the old holders built? | "All pass to the taker" |
| 8 | How long is it safe after a capture? | "45 minutes, configable" |
| 9 | How long to break the standard, one attacker, mid-game weapons? | "About 10 minutes" |
| 10 | Can the old holders win neutral ground back? | "Yes, same rule" (whoever holds the circle for the full time, old holders included) |
| 11 | How many outposts may one guild or lone player found? | "full server config authority" |
| 12 | Where do the kit's pieces sit in the hammer? | "Their own tab" |
| 13 | What colour does a guildless holder show? | "use the designer from ShipWright" (Sailwright's painter: `Sailwright/UI/PainterPanel.cs`, main and second colour, pattern, emblem) |
| 14 | Does an admin in the circle count? | "Not in god or ghost mode" |
| 15 | What does the supply trickle give? | "both 1 and 2" (a server-set list, and each biome's own goods) |
| 16 | What does founding cost? | "Mid-game, heavy" (core wood, iron, leather and a trophy; a server setting) |

## What an outpost is

An outpost is a small territory an admin marks, with the new rule **Capturable** switched on. A guild takes it by standing
at its standard, uncontested, until a timer fills. The guild that holds it is treated as the territory's members: they
build there, open its chests, and get its buff. Everything else a territory already does (map outline, entry banner,
ground border) keeps working and shows who holds it.

---

## Part A: the capture rule (TerroritySmellatory 0.7.0)

### A-1. Marking an outpost

- **A1.** The panel's Rules tab has a **Capturable** switch. Only an admin can set it, like every rule.
- **A2.** A Capturable territory is always a war zone: the server writes its PvP as *Forced on* and the panel shows that
  row locked.
- **A3.** The server clears two rules on a Capturable territory, because either would make it impossible to take:
  *Buildings cannot be damaged* (holders could wall the standard in) and *Keep non-members out too* (attackers could not
  enter). The panel greys both while Capturable is on. This follows the existing prerequisite cleaning
  (`Territory.CleanFlags`, `Core/Territory.cs:487`).
- **A4.** A Capturable territory may sit inside a continent, but nothing may sit inside it. The server refuses a
  sub-territory inside an outpost, and refuses Capturable on a territory that has sub-territories.
- **A5.** Capturable, the holder and the standard's position are always the outpost's own. They never follow a parent.
- **A6.** The capture point is the middle of the outpost's first part unless the admin moves it: **Set the standard here**
  in the panel, or `terr_standard <id>`, stores the admin's position. The server refuses a point outside the outpost.
- **A7.** Nobody can build inside the capture circle, holders included, so the fight for the standard is in the open.
  Admins are exempt while `AdminsBypassProtection` is on.

### A-2. Who holds it

- **A8.** The holder is a guild in Smoothbrain's Guilds mod, stored as the guild's id and name. A new outpost is unheld.
- **A9.** A player in the holding guild is treated as a member of the outpost: build, door, chest and harvest protection
  let them through. Each player's own game reads its own guild (`Guilds.API.GetOwnGuild()`), the way TortalPortal's guild
  portals already do (`TortalPortal/PortalAccess.cs`).
- **A10.** The outpost's owner and member list still work. An admin can add named players who are let through whoever
  holds it.
- **A11.** Guilds is a soft dependency, reached by reflection. Without Guilds installed the Capturable switch is greyed
  with the reason shown, and an existing Capturable outpost stays unheld and cannot be taken.
- **A12.** If the holding guild is deleted, the outpost becomes unheld. If it is renamed, the stored name follows.
- **A13.** An admin can set or clear the holder: `terr_holder <id> <guild name>` and `terr_holder <id> none`.

### A-3. Taking it

The server runs this, once a second, for every Capturable outpost. No player's own game decides who won.

- **A14.** A player counts as present when their character is alive and within `CaptureRadius` of the standard, measured
  flat (height ignored). The server reads each player's position from their character, as the guards' call already does
  (`Rules/Guards.cs:494`). A dead player does not count.
- **A15.** Present players are sorted by guild. Holding guild: defenders. Any other guild: attackers. No guild: not
  counted, they neither take nor block.
- **A16.** Progress rises while exactly one attacking guild has at least `MinAttackers` present and no defender is
  present. It fills in `CaptureSeconds`.
- **A17.** Progress freezes (contested) while a defender is present with attackers, or while two attacking guilds are
  present together.
- **A18.** Progress falls at twice the fill rate while no attacker is present. A second guild cannot continue the first
  guild's progress: it starts once the bar has fallen to zero.
- **A19.** At full progress the attacking guild becomes the holder. The server saves the world's territory file and
  sends every player the change.
- **A20.** After a capture the outpost is locked for `CaptureLockMinutes`: no progress can start. The lock is saved, so
  a server restart does not clear it. Progress in flight is not saved; a restart resets it to zero.

**A defender must be online** (the owner, 2026-12-06: "in from the start"). Numbered after the rest so earlier numbers
stay put.

- **A35.** Progress on a held outpost can start only while its holders are awake: at least `MinDefendersOnline` players
  of the holding guild are connected to the server, anywhere in the world, or were within the last
  `DefenderGraceMinutes`. The server works this out itself from the players connected to it.
- **A36.** An attack that has started is never stopped by the holders leaving. Once progress is above zero it runs by
  A16 to A18 until it completes or falls back to zero. Logging off does not save an outpost.
- **A37.** An unheld outpost can always be taken. A held outpost whose guild has had no player online for `AbandonDays`
  can be taken with nobody online, so a guild that stops playing does not keep its outposts for ever. The server saves
  when a holder was last seen.
- **A38.** An attacker standing in the circle of an outpost that cannot be taken for this reason is told why, where the
  bar would be ("The holders of Hrafnvirki are away. It cannot be taken now.").

### A-4. What players see

- **A21.** Every player inside the outpost sees a capture bar while progress is above zero or the outpost is contested:
  the attacking guild's name, the fill, and the word *Contested* when frozen.
- **A22.** Online players of the holding guild get one top-left message when an attack starts on their outpost
  ("Hrafnvirki is under attack"), at most once per attack.
- **A23.** Every online player gets a centre message when an outpost changes hands ("Wolves of Ymir took Hrafnvirki").
- **A24.** The entry banner and the panel's **Here** card name the holding guild. `{owner}` in the banner text is the
  holding guild's name on an outpost; an unheld outpost says so.
- **A25.** The panel's **All** list shows each outpost's holder and, while locked, the time left.
- **A26.** If the kit mod (Part B) is installed, the server posts the standard at the capture point, the way it posts
  guards. Without the kit the rule works the same with no standard, and the ground border marks the outpost.

### A-5. What holding gives

- **A27.** Holders get what members get today: building, doors and chests, and harvesting, as the outpost's rules say.
- **A28.** On an outpost the Sanctuary buff is given to holders only. (Today it is given to everyone inside:
  `Rules/Presence.cs:108`, `Rules/Sanctuary.cs:58`. Ordinary territories keep that.)
- **A29.** Everything standing in the outpost passes to the new holder: they may open its chests and take down its
  pieces. That is the prize.

### A-6. Settings, saved data, the wire

| Server setting (synced) | Default | Range |
|---|---|---|
| `CaptureSeconds` | 300 s | 30 to 3600 s |
| `CaptureRadius` | 12 m | 4 to 40 m |
| `CaptureLockMinutes` | 60 min | 0 to 1440 min |
| `MinAttackers` | 1 | 1 to 10 |
| `MinDefendersOnline` | 1 | 0 to 10 (0 turns the rule off: an outpost can be taken with nobody online) |
| `DefenderGraceMinutes` | 15 min | 0 to 120 min |
| `AbandonDays` | 7 days | 0 to 90 days (0 means never) |

- **A30.** New rule name in the world file: `"Capturable"`. New keys: `"standardX"`, `"standardZ"`, `"holderGuild"`
  (id), `"holderGuildName"`, `"capturedUtc"`, `"holderSeenUtc"`. A file that uses them says `"version": 8` (the file
  version is 7 today, `Net/TerritoryJson.cs:85`). Older files read as before.
- **A31.** `TerritoryFlags.Capturable = 1 << 16` (bits 0 to 15 are taken). Territory record version 3 becomes 4 and
  protocol version 3 becomes 4; the new fields are appended, never reordered.
- **A32.** One new message, server to client, on the per-peer connection like the others:
  `TerroritySmellatory_Capture` (the bar's state, and the two notices). Clients send nothing new.
- **A33.** The ServerSync floor becomes 0.7.0: server and every player update together.
- **A34.** The capture step is a pure function (`CaptureMath`: state, who is present by guild, whether the holders are
  awake, seconds passed, settings in; new state out) so the off-game harness tests every case in A14 to A20 and A35 to
  A37 without a game.

### A-7. To verify before building (each is NOT ASSESSED today)

1. **Guilds on a dedicated server.** `Guilds.API` 1.1.14 has `GetPlayerGuild(PlayerReference)`, `GetGuild(int)` and
   `GetGuilds()`, read from the DLL's metadata. Not shown: that they return data on a dedicated server, and what
   `PlayerReference.id` holds for a connected peer. Probe: a small plugin in the Blood Fury test profile that logs
   `GetGuilds()` and `GetPlayerGuild` for each peer on the server.
   **If it fails:** each player's game reports its own guild id to the server on joining and on change (one more
   message, client to server). That is client-claimed, the same trust as the player id the mod already uses.
   The "holders are awake" check (A35) uses the same lookup, so it stands or falls with this probe.
2. **The guild's colour.** READ 2026-12-06 from the Guilds 1.1.14 DLL, not run: `GuildGeneral.color` is an HTML hex string
   (written with `ColorUtility.ToHtmlStringRGBA`, parsed with `#` in front by `ColorUtility.TryParseHtmlString`), empty for a
   guild that never set one. Still to try in the game: that a guild made in the test profile has a parsable value, and
   that the server sees it. The outpost's map colour, the standard's cloth and the tents (B16) take it.
3. **Two players in a forced-PvP territory.** 0.6.0's world PvP rule has no test with two players hitting each other
   (TerroritySmellatory `STATUS.md`). The owner's playtest of 0.6.0 comes before this work is released.

### A-8. Left out of the first version

- Players founding outposts themselves.
- Capture hours.
- A resource trickle, taxes, or a respawn point granted by the mod (a holder's own bedroll already works).
- Taking an outpost by destroying something.
- Holders by group or by player when Guilds is absent.

### A-9. Known edges, accepted

- A bed the previous holders left inside still spawns them there until the new holders take it down.
- A holder who walls the outpost's edge slows attackers down. Walls can be broken (A3) and the circle is clear (A7).
- A player with no guild cannot take or defend an outpost (A15).
- One holder online anywhere in the world makes every outpost of that guild takeable, however far away they are (A35).
- A guild with nobody online keeps its outposts safe for up to `AbandonDays` (A37).
- An attacker in the circle learns whether the holders are online (A38).

### A-10. Changed by the owner's answers (2026-12-06). Not built; numbers continue so earlier ones stay put

- **A39.** *Destroy, then hold* (answer 1; replaces the start of A16). While a held outpost's standard stands, no progress
  can start. Breaking the standard makes the outpost neutral (unheld) at once. On neutral ground A16 to A18 run as
  written, and at full progress the server posts the taker's standard.
- **A40.** *Same rule for everyone* (answer 10). On neutral ground the old holders are one more side: they take it back
  only by holding the circle, uncontested, for the full time.
- **A41.** *Anyone* (answer 2; replaces A8, A15 and the last line of A-8). A side is a guild, or a guildless player alone.
  The holder is stored as a guild (id, name) or a player (id, name). A9, A22, A24 and A28 read "the holder" for either.
- **A42.** *A defender is online* (answer 4; A35 to A38 stand) now guards the standard: it takes no damage while its
  holders are away. For a lone holder, "the holders" is that player.
- **A43.** *Both* (answer 5; replaces the first line of A-8). Besides admin-marked sites, a player founds an outpost by
  building the standard (B6). The server makes a Capturable territory round it, held by the builder's side.
- **A44.** *Full server config authority* (answer 11). Server settings, all synced: whether players may found at all, how
  many founded outposts one side may have, the least distance between two outposts, the founded outpost's radius. A
  standard built against them is refused, and its materials returned.
- **A45.** *Supply trickle* (answers 6 and 15). While an outpost is held, the server adds items to its supply cache
  (`OP_SupplyCache`) on a timer until the cache is full: a server-set list, plus a list for the outpost's biome. Both
  lists, the interval and an off switch are server settings.
- **A46.** *Admins* (answer 14; replaces open question 3). An admin in god mode or ghost mode is not counted: they neither
  take, defend nor block.
- **A47.** *Lock* (answer 8). `CaptureLockMinutes` defaults to 45, not 60.
- **Open, from the answers:** how the server keeps a client from damaging a standard whose holders are away (A42: the
  blow lands on whichever game owns the standard); what a founded outpost's radius should default to. Both settled in A-11.

### A-11. Built 2026-12-07, and what the lead decided while building (the owner was told each; none objected to yet)

The owner, 2026-12-07: "i just notced in GuildyMcWarface, there is no mention of PVP or the takeover mechanic?", then
"get it all done" and "use 4 subs of sonnet to build our and you review", then "go go go", then (asked whether the client
autotests may run once the job gate is clear) "Yes, when clear".

- **A48. A shielded standard that falls is put back** (settles the first open point). Each game refuses damage to a standard
  whose `OP_shield` is 1 (both `WearNTear.RPC_Damage` and `ApplyDamage`); the SERVER is the authority: a standard that
  disappears while the server's own shield was up is posted again, the holder keeps the outpost, the holders are told.
- **A49. Founded outposts:** radius 30 m by default (`FoundedOutpostRadius`, the kit's own outpost radius); one founded
  outpost per side (`MaxFoundedPerSide`); 150 m between capture points (`MinOutpostDistance`); a founded outpost starts
  locked like a captured one, with build and access protection and a holders-only Sanctuary (regen x1.25, two settings).
- **A50. A founded outpost left neutral expires** after `FoundedNeutralExpiryMinutes` (30; 0 keeps it). NOT in the owner's
  answers: the lead's addition so abandoned founded outposts do not pile up. Admin-marked outposts never expire.
- **A51. Sides are resolved by the server.** Guilds 1.1.14 reads its guild files on the server (decompile), so the server
  asks Guilds for each connection's guild; a guildless player is a side alone. Nothing a client says about its guild is
  believed. Read from the decompile, never run with Guilds loaded.
- **A52. The grace after the last holder logs off applies only when NO holder is online.** As first written,
  `MinDefendersOnline` above 1 would have done nothing.
- **A53. The standard's ground.** A dedicated server knows only the world's original height, so the first player's game to
  load a server-posted standard moves it onto the real ground (height only) and the server reuses that height.
- **A54. A deleted guild's outposts go neutral, a renamed guild keeps them** (A12), but a guild counts as gone only after
  two minutes missing with no failed lookup and a non-empty guild list.
- **A55. Founding is judged by the server.** A standard already standing when the server starts is left alone (worlds
  from the kit's 0.1.0 keep their standards); the builder must be within 100 m of a new one; a refused standard is removed
  and its cost refunded once by the builder's own game on the server's notice.
- **A56. An outpost's standard drops nothing when it falls and is its holder's alone to paint** (kit 0.2.0): vanilla's
  one-third drop on a free server-posted standard would have printed iron and trophies.
- **A57. The supply trickle** skips a cache that is open or has a player within 12 m, and writes nothing unless the item
  counts before and after add up.
- **A58. Standards brought up in the same release** (the owner's standing rule): TerroritySmellatory's panel is a
  menus-v2 window, and every player-visible string of the mod is 9L (473 keys, English and nine machine translations).
  The server's replies stay English on the wire and are worded by each reader's game.
- Not built: capture hours; taxes; a respawn point granted by the mod. Not assessed: everything that needs a second player.

---

## Part B: the war-camp kit (GuildyMcWarface)

### B-1. The mod

- **B1.** Pure BepInEx, no Jotunn, like most of the stable. Piece registration follows `AwayFromHome/KeeperStone.cs`,
  which documents the three traps of that path.
- **B2.** Installed on the server and every player. A server that cannot resolve a piece's prefab destroys it for good
  (same file).
- **B3.** The art ships as one LZ4 bundle file beside the DLL, built with Unity 6000.0.85f2, the game's own version
  (`libs-Tools/CURRENT-GAME-VERSION.md`; that editor is installed on this machine).
- **B4.** No hard link to TerroritySmellatory in either direction. TerroritySmellatory finds the standard by prefab name
  (`OP_Standard`) and works without it; the kit's pieces are plain build pieces anywhere in the world.
- **B5.** The eleven build pieces are built at a workbench from vanilla materials (wood, core wood, deer hide, leather
  scraps, resin, iron nails). No new items. Changed 2026-12-06 (answer 12, "Their own tab"): they sit in the hammer's
  own war-camp tab (B17), not the existing tabs.
- **B6.** Changed 2026-12-06 (answers 1, 5, 9, 16). The standard can be broken: its health is a server setting, set so one
  attacker with mid-game weapons needs about 10 minutes. It is also a hammer piece, so a player can found an outpost
  with it, at a heavy mid-game cost (core wood, iron, leather and a trophy; a server setting), and the server can switch
  player building off. The server still posts it on admin-marked sites and after a capture.
  The owner, 2026-12-06: "20k hp". So the default is 20000, which by the same sum (about 50 damage a second kept up, my
  assumption, not timed) is nearer 7 minutes than 10 for one attacker; the owner's number stands.
  (Was: "not buildable by players, cannot be damaged, and is posted and removed only by the server".)
- **B7.** Its cloth is a separate material slot tinted in code, so it can show the holder's colour.
- **B17.** The kit has its own hammer tab holding all its pieces (answer 12).
- **B18.** The package manifest lists Guilds (`Smoothbrain-Guilds`) as a dependency (the owner, 2026-12-06). The DLL still
  reaches Guilds by reflection and loads without it.
- **B19.** A guildless builder or holder designs their cloth in a painter like Sailwright's (answer 13: main and second
  colour, pattern, emblem), and the design is saved on the piece like the colour of B16. Replaces B16.3's fixed oxblood
  once built; until then a guildless builder gets oxblood.
  Built 2026-12-06 (the owner: "build the ui for the colors like asked"), not yet run in a game:
  - It opens with the game's own keys, no key binding: Use on the standard, both tents and the pennant line; Shift + Use on
    the bedroll and the supply cache, whose plain Use stays vanilla's bed and chest.
  - Who may paint: the piece's builder or an admin, and only a player with no guild. The piece's network owner checks again
    before writing. A guildless HOLDER who did not build the standard cannot paint it until the capture rule says who holds.
  - The design is one string on the piece (`OP_design`, Sailwright's shape) and becomes the player's own: their next cloth
    pieces are stamped with it. Reset takes it off.
  - Only the standard's banner shows pattern, second colour and emblem; tiling cloth (tents, tarp, groundsheet, pennants)
    shows the main colour. The emblems are the banner's own approved raven (recoloured, resized or removed) and five of
    Sailwright's. How painted banners and the painter look: approved by the owner on 2026-12-07 from
    `evidence/client-run2-sheet-a.jpg` (one design, quartered with a wolf). All patterns offline: `evidence/painter-banner-preview-offline.png`.
  - One server setting: `5 - Painter / Enabled`.

### B-2. The pieces

Standard, palisade wall, palisade gate, watch platform, spike barricade, war tent, command tent, bedroll, supply cache,
weapon rack, signal brazier, pennant line. One card each in [art/ASSETS.md](art/ASSETS.md).

- **B8.** Walls, gate and platform sit on vanilla's building grid and snap to vanilla wood pieces. Snap positions are
  read from the game's own pieces, not guessed.
- **B9.** The gate is a working door (vanilla `Door`), the bedroll a working bed (`Bed`), the supply cache a chest
  (`Container`), the brazier a fire (`Fireplace`). Vanilla components, driven the vanilla way.
- **B10.** A bed in either tent can be slept in. The game's rule, read from 1.0.32 (`Bed.CheckExposure`,
  `Cover.GetCoverForPoint`): a roof straight above the sleep point, and at least 14 of 17 fixed rays blocked. The rays
  keep to the world's axes and start 0.5 to 0.87 m from the sleep point, so a bed under a low slope fails; that is why
  the war tent has upright walls. The tents' colliders are built to match the canvas the rule was measured on.
- **B14.** Both tents hold beds, storage and players (the owner, 2026-12-06). War tent: two bedrolls, a large chest and
  three standing players. Command tent: two bedrolls, the supply cache, a large chest and four standing players beside
  its map table. Measured on the models by `art/blender/op_fit.py` (PASS, 16 of 16 and 20 of 20 checks; sleep rule 14
  or 15 of 17 at the worst of 24 headings). NOT ASSESSED until the colliders exist and it is tried in the game.
- **B11.** Every piece places cleanly: convex colliders only, pivot at the footprint centre and lowest point.

### B-2c. 0.3.0: storage and cooking in camp (the owner's approval of the lead's plan, 2026-12-13)

The lead's plan, section 2 (the studio's coordinated plan of 2026-12-13, kept outside the repo).
Thirteen pieces from 0.3.0: the twelve above, then the camp spit (the armor rack left 0.3.0: B21).

- **B20.** The weapon rack holds real weapons and shields (the owner chose a display rack with new art over a weapons-only
  chest, 2026-12-13). Each slot holds one item, drawn the way vanilla's item stand draws one. Weapon slots take one- and
  two-handed weapons, bows, tools and torches; shield slots take shields; nothing without an attach point hangs. A player
  hangs what they hold with Use, or an item from the hotbar, and Use on a hung item takes it down. The rack keeps its items
  while nobody is near, and drops them when it breaks.
  - **How each item hangs (the owner's verdicts and answer q01, 2026-12-13: "short weapons need to hang from top down").**
    One-handed weapons and tools (sword, axe, mace, club, knife, pickaxe, torch, and the like: one-handed, tool, torch and
    left-hand types, spears excepted) hang head down from the pegs of the top rail, on the rail's face, grip end up. Spears,
    atgeirs, bows, crossbows and staffs stand in the bays on the ground, leaning on the rail. Shields hang face out at the ends,
    clear of the posts. An item too long to hang clear of the ground stands instead.
  - **The server decides (hard rule 3).** A player's game asks over its own connection; the server checks that the player
    stands within 6 m, the slot, the item, and access (vanilla's ward rule read from the wards' ZDOs, and TerroritySmellatory's
    territories when that mod is installed), then writes the rack and answers. No item is made or lost on the way: a put
    leaves the bag first and comes back on a refusal or when no answer comes. What the server cannot check: what was in the
    player's bag (Valheim keeps the inventory on the player's own game).
  - **Art:** the weapons modelled into v1 come off and slot markers go on: the four-step art pipeline again (ASSET-010 v2).
    The owner approved the shape on 2026-12-13 after three rounds (art/PICKS.md: round 3, heavy wear: squared hewn beams,
    double-sided, 8 weapon and 2 shield slots). Until the final look is approved and baked, the rack keeps v1's art and uses that
    shape's slot layout, built in.
- **B21.** ~~The armor rack is vanilla's armour stand under the kit's name.~~ OUT OF 0.3.0 (the owner, 2026-12-13: "uhhh thats
  vanilla" on the feature page, then answer q03 "drop the armor rack from 0.3.0 and ship it later"). A later version, with art
  of its own through the art pipeline.
- **B22.** The camp spit is vanilla's cooking station made to burn its own wood, as vanilla's oven does (wood as fuel: 10
  held, 2000 s each, both server settings), with a small fire of its own (the owner's verdict "fire need flame to cook" and
  answer q02, 2026-12-13): flames and a glow while it has wood, NO smoke, it warms the players near it and counts as a fire for
  resting, like a campfire; it burns a player who steps into the flames, as a campfire does, but never a piece, so never the tent. It is no Fireplace, so it cooks under a tent's roof where
  an open fire fails its smoke and roof checks. It fits in both tents beside B14's furniture (the fit test, `Unity\Assets\Editor\GmwFit.cs`). Vanilla look.

### B-2b. Cloth colour (the owner, 2026-12-06: "make the tent color take on build colors or a guild standard?")

Valheim 1.0.32 has no colour system for build pieces (checked in the decompile: only skin and hair colours exist), so
the colour comes from this mod.

- **B15.** The canvas of both tents, the supply cache's tarp and the bedroll's groundsheet is undyed in its texture and
  tinted by code, one colour per placed piece, like the standard's banner and the pennants. With no colour it is oxblood.
  Shown in `art/preview/final-v2/colour_proof.png`.
- **B16.** Where the colour comes from, in this order (chosen by the owner, 2026-12-06: "Guild colour"):
  1. a piece standing in a held outpost takes the holder guild's colour, and changes when the outpost changes hands,
     exactly as the standard does;
  2. elsewhere, a piece keeps the colour of its builder's guild at the moment it was built;
  3. a builder with no guild gets oxblood.
  Not in this version: a colour the builder picks at placement.
  How 1 is built (2026-12-06), so the kit needs no link to the capture rule: an outpost, to the kit, is the ground within
  `OutpostRadius` metres of a standing `OP_Standard` (a synced setting; 30 m by default, the owner's "radius 30m(configable)", 2026-12-06; 0 turns it off; the nearest
  standard wins), and its colour is whatever that standard shows. Cloth pieces there follow it within about a second and
  keep their own colour underneath for when the standard is gone. The capture rule recolours an outpost by writing
  `OP_tint` on the standard, or by replacing it.
- The piece's colour is saved on the piece (its ZDO), so every player sees the same colour, and it is applied per piece
  without making a new material for each. Guilds 1.1.14 stores a guild's colour as an HTML hex string: its guild create
  and edit screens write it with `ColorUtility.ToHtmlStringRGBA`, readers put `#` in front and parse it with
  `ColorUtility.TryParseHtmlString`, and a new guild's value is empty (read from the DLL, not run). An empty or
  unparsable value means no colour: the outpost's own colour from TerroritySmellatory is used, then oxblood.

### B-3. PvP numbers

- **B12.** Each piece's health, damage resistances and cost are set against its nearest vanilla piece, read from the
  game's data: palisade against the stake wall, gate against the wood gate, platform against wood floor and poles,
  cache against the reinforced chest. Target: an outpost wall costs more than a wood wall and takes about twice as long
  to break, so a defended outpost holds for minutes, not seconds. The numbers are NOT ASSESSED until read and tried.
  The owner, 2026-12-06: "x1.25 hp": each default multiplier is the first build's times 1.25 (wall 1.25, gate 3.125,
  platform 2.5, barricade 0.625, war tent 1.875, command tent 3.125, bedroll, cache and pennants 1.25, rack and brazier 2.5).
- **B13.** The numbers are server-synced settings, so they can be tuned on Blood Fury without a new release.
  The owner, 2026-12-06: "all options should be server sync'ed and server authoritive". So EVERY setting of the kit is
  synced and locked to the server's value; the kit has no client-only option. The same holds for part A's settings.

### B-4. Art process

The four owner-gated steps (global rules, `art-pipeline`): model in flat colours, the owner approves the shapes, texture,
the owner approves the final look. Nothing is baked into a bundle or wired into the game before the second approval.

**Tools (2026-12-06):** Blender 5.3.0 is installed at `C:\Program Files\Blender Foundation\Blender 5.3\blender.exe`
(the owner's OK that day) and a headless render through `heavy.ps1 4G` worked. The Blender-Unity Pipeline Kit is on
the studio's file share, not local; it is copied once, paced, when modelling starts.

---

## Part C: two-sides mode and war quests (0.4.0, 2026-12-26)

A realm with two fixed guilds instead of players' own: a player chooses a side by walking through one of two portals on the starter island. The realm it is
made for has no winner and no rounds, only constant PvP. **Both new parts are off by default:** a server that runs 0.3.0 finds nothing changed after the
update.

The owner's words (2026-12-26): "Red and Blue"; the portals keep the sides even, "no more that 3-4 on 1 side or the other", counted by who was on in the
last 7 days ("yes, count the last 7 days"); who leads is the guilds' own business ("its up to the guilds to elect a leader or plan the attacks together");
"fresh start each time" for a season.

### C-1. The claims

| # | Claim | Where |
|:--|:--|:--|
| C1 | Two portals, one per side: vanilla's portal in the side's colour. The server decides at each: no side yet = the account joins and is sent to that side's home; own side = home; the other = refused; nobody can build, break or rename them | `src/Sides/SideGates.cs`, `SidesServer.Judge`, `Core/SideRules.cs` |
| C1b | Beside each portal stands vanilla's sign, a part of the portal itself (nobody can write on it, break it, take it or run into it): the side's name in its colour, and one line for whoever reads it: join, closed until the other side catches up, way home, not your side, not open yet | `src/Sides/SideSignBoard.cs`, `SideSign` in `Core/SideNews.cs` |
| C2 | The side belongs to the ACCOUNT (the platform id the server reads off the connection): every character of it lands on the same side by itself | `Core/SideStore.cs`, `SidesServer.Look` |
| C3 | A side takes nobody new while it leads by more than `MaxLead` (3) accounts, so its portal shuts at a lead of 4. Counted are accounts seen in the last `CountedDays` (7). Whoever has a side always gets through their own portal | `SideRules.GateOpen`, `SideStore.Count` |
| C4 | In two-sides mode the server alone manages the two guilds: it makes them, fills them from its side store every 5 seconds, everybody an ordinary member. Whoever left or was put out is back. The buttons for making, leaving, editing and searching a guild are gone. Another side only by an admin's command or a new season | `SidesGuilds.cs`, `Core/GuildMessages.cs`, `SidesClient.PatchWindows` |
| C5 | Without a bed a player of a side wakes at that side's home | `SideHome` in `SidesClient.cs` |
| C6 | The name over a player's head has the side's colour, and only there (Lords & Ladies' way) | `SidePlate`, `SidePlateScope` |
| C7 | The two portals are the only ones: players' own do not connect and are not in the hammer; nothing is destroyed (`OnlySidePortals`) | `SidesServerPatches`, `SidesClient.HidePortals` |
| C8 | A new season by command or by a file: everything of the old one is copied to the archive and checked first, then nobody has a side. A new world with the old name is a new season by itself. Nothing is ever deleted | `SidesServer.NewSeason`, `Files.Archive` |
| C9 | War quests, moved in from an earlier server plugin of ours (captures, foundings, hidden camps, zone kills; TerroritySmellatory's events drive QuestyMcTreasureface). The words are the server's own file; the mod ships none. Without either partner the mod loads and says what is off | `src/War/` |
| C10 | Fail closed: without Guilds or its hooks, or with a side store that cannot be read, the portals stay shut and no file is written over | `SidesServer.Shut` |

### C-2. The files (all under `BepInEx/config/GuildyMcWarface/`, on the server)

**`two-sides.json`**, the season's setup, written by a script or by the commands; read again within 5 seconds of a change. A broken value is said in the log
and its default used; a file that is no JSON changes nothing.

```json
{ "format": 1,
  "red":  { "guild":  { "name": "Red",  "color": "#FF4A3D", "icon": 1, "id": 1, "description": "" },
            "portal": { "x": -6, "y": null, "z": 10, "yaw": 90 },
            "home":   { "x": -700, "y": 41.5, "z": 200, "yaw": 45 } },
  "blue": { "guild":  { "name": "Blue", "color": "#6AA0FF", "icon": 2, "id": 2, "description": "" },
            "portal": { "x": 6, "z": 10, "yaw": 270 },
            "home":   { "x": 700, "z": -200 } } }
```

- `portal`, `home`: `x` and `z` are needed; without `y` (or with `null`) the world's ground is used; `yaw` in degrees, 0 is north. `null` for the whole place
  takes it away. A side without a home keeps its portal shut.
- `guild.name`: 1 to 32 letters, digits, spaces, `-`, `_`, `'`. The mod makes the guild when there is none of that name; `id` is its number then (0: the next
  free one). TerroritySmellatory keeps an outpost's holder by that number, so a script can give outposts to a side before anybody has joined.
  A new name in the middle of a season makes a new guild; the old one stays, empty.

**`season-reset`** (any content, may be empty): ends the season within 5 seconds, or at the next start. The file moves into the archive when it is done; when
it cannot be done nothing is cleared, the log says why, and the file stays.

**`worlds/<world>.sides.json`**: the server's own, never to be written by hand while it runs: season, the world's id, and per account the side, since when, last
seen and the characters. **`worlds/<world>.deeds.json`**: outposts taken and founded and camps found, per character.
**`archive/<time>-<world>-season-<n>/`**: both of these, `two-sides.json`, `Guilds/<name>.yml`, `why.txt`.

**`war-quests.json`**: `format` 1, `owner` (the name the quests are from), `prefix` (every quest id starts with it; small letters, ends in a dot; players'
records keep it, so never change it), `set`, `giver_nothing`, `biomes` (`meadows`, `blackforest`, `swamp`, `mountains`, `plains`, `mistlands`) and `quests`: any of
`cap_any`, `cap_held`, `cap_week`, `found`, `hunt_find`, `hunt_take`, `hunt_biome` ($1 the land), `conquest_camp`, `conquest_biome` ($1 the land), `zone` ($1 the
territory, $2 how many, $3 metres), each with `title`, `offer`, `progress`, `complete`, `label`. A quest that is not in the file is not offered. The empty form is
written beside it as `war-quests.TEMPLATE.json`. Read when the world starts, or when the setting is switched off and on.

### C-3. The commands (admins, in the console; the server checks its admin list and answers there)

`gmw_sides` · `gmw_portal <red|blue> [x z | x y z [yaw] | clear]` · `gmw_home <red|blue> [the same]` · `gmw_side <player or platform id> <red|blue|none>` ·
`gmw_season reset confirm`. Without a place, `gmw_portal` and `gmw_home` take the spot the admin stands on.

### C-4. What came over from the earlier server plugin, and what did not

Over: the three Territory hooks, the zone-kill count, the quest document, the credit rules, the pay, the conquest missions that replace a find quest when no camp
is hidden any more, the ledger (now the season's "deeds", with names). Not over: the warpath's five ranks and the founder's rank (no ranks from us), the quest
words (they belong to the realm that uses them), the English word overrides (the whole text is a file now).

### C-5. Known limits

- 9L: the quests are in the words of the server's file, the same for everybody, until QuestyMcTreasureface can show each player their own language.
- With `two-sides.json` holding no height, a player's game sets the portal on the ground it has loaded; the server goes by x and z only.
- The portals' colours and the sign are worked out from the game's data (`SideGate.Paint` says where each part keeps its colour); how they look is the owner's to judge, from pictures.

### C-6. Room left, not built (the owner's open list)

- **A hall of names:** `deeds.json` has takes, foundings and finds per character with names, and stays in each season's archive.
- **Opening hours of the passes, help for the weaker side, tribute for a holder:** the count per side is `SidesServer.Counted`; the holders are
  TerroritySmellatory's (`TerritoryHooks.Territories`). Nothing in the files' formats stands in the way: unknown fields are ignored.

## Part D: the season's points (0.4.0, 2026-12-26)

Three passes and a handful of outposts to fight over, placed once per season from a file. TerroritySmellatory (0.7.4 or newer) owns the outpost, the capture and
the camp; this mod says which there are, when they may be taken, how fast, and when a pass goes back to nobody. Only in two-sides mode, and only when the
file is there. The owner's words (2026-12-26): a pass can only be captured while enough of both sides are on; "passes reset every 4-6 hours even with no one
on"; the side that holds fewer points captures faster; a season is 8 weeks and every season gets a new map, so no place is in the code.

| # | Claim | Where |
|:--|:--|:--|
| D1 | The points stand once, unclaimed, where the file says, under its names, and are found again after a restart. They are on the map from the start; the ready-made camp (TerroritySmellatory's, unchanged) goes up when a player first comes within 250 m | `src/Sides/PointsServer.cs` Match, TerroritySmellatory `Rules/PlacedCamps.cs` |
| D2 | A pass can only be taken while `PassPlayersPerSide` (2) accounts of BOTH sides are on: no capture starts, and the standard of a held one takes no damage. Whoever left less than `StillCountsMinutes` (10) ago still counts, and a capture that runs is not stopped, so logging off saves nothing. Outposts: `OutpostsNeedBothSides` (off) | `PointRules.EnoughOn`, `PointRules.On` |
| D3 | Each pass goes back to nobody after a time drawn anew between `PassResetHoursMin` (4) and `PassResetHoursMax` (6), in real time, on an empty server and while it is off (then once, at the start). Each has its own clock, kept as a moment in UTC. The players are told, the camp's gates stand open, and no quest pays for it | `PassClock`, `PointsServer.Clock` |
| D4 | A side takes a point `BehindFasterPercent` (15) % faster for each point it holds fewer than the other, at most `BehindFastestTimes` (2) times as fast; level or ahead: as usual. Outposts: `OutpostsBehindFaster` (on) | `PointRules.Speed` |
| D5 | A new season: every point is nobody's, every clock starts anew, what is missing of a camp goes up again. In a new world they are placed anew | `PointsServer.NewSeason`, `LoadStore` |
| D6 | Without the file, without two-sides mode, without TerroritySmellatory or with an older one: nothing of this happens, and an older one is said in the log | `PointsServer.Connect`, `Keep` |

The formats of all season files, for whoever writes them: `docs/SEASON-FILES.md`.

**`points.json`** (in `BepInEx/config/GuildyMcWarface/`), written by a script, read again within 5 seconds of a change:

```json
{ "format": 1,
  "points": [
    { "name": "North Pass", "kind": "pass",    "x": 60,    "z": 1390, "yaw": 90 },
    { "name": "West Mill",  "kind": "outpost", "x": -1200, "z": -500, "yaw": 45 } ] }
```

- `name`: 1 to 32 letters, digits, spaces, `-`, `_`, `'`, each only once; the players see it. A point is known by its name: another name is another point.
- `kind`: `pass` or `outpost`. `yaw` turns the whole camp (degrees, 0 as it was drawn, clockwise); it may be left out. The height is the ground's.
- A point changed in the file is taken away and placed anew (nobody's); one taken out of the file goes. While an entry has a slip in it, nothing is taken away
  or moved, only new points are placed. A file that cannot be read at all changes nothing.
- The camp needs a dry, fairly level place some 60 m round: the server levels it, at most 7.5 m up or down, and says in the log when a place is steeper or wetter.

The server's own list is `worlds/<world>.points.json` (which outpost each point is, and when a pass goes back to nobody); both files go into a season's archive.
`gmw_sides` shows an admin every point, who has it, whether it is closed now, and the moment.

Known limits: a wall broken in a fight stays broken until a new season; the moment is not shown to players; TerroritySmellatory keeps its territories by the
world's NAME, so outposts players founded in the last season stay on the map of a new world with the old name (give the new world a new name).

## Order of work

| # | Step | Needs | Can run beside |
|---|---|---|---|
| 1 | Owner's two-player playtest of TerroritySmellatory 0.6.0 | a second player | everything |
| 2 | Guilds probe on a dedicated server (A-7.1) | the Blood Fury test profile | 4 |
| 3 | Capture rule, 0.7.0: harness first, then server, panel, bar | step 2's answer | 4 to 7 |
| 4 | Pipeline kit copied local (Blender is installed, 2026-12-06) | the file share reachable | 2, 3 |
| 5 | Model the twelve assets, audit, **owner approves shapes** | step 4 | 3 |
| 6 | Texture, audit, **owner approves the final look** | step 5 | 3 |
| 7 | Bundle, piece wiring, numbers (B12), server smoke | step 6 | 3 |
| 8 | Two-player capture test on a test server | steps 3 and 7, a second player | |
| 9 | Blood Fury pack update | step 8 | |

Step 9, per the pack's notes (`BloodFury-Modpack/NOTES.md`): both mods' rows in `versions.tsv`, both DLLs on the
DwarvenDefender Whitelist (it is a list of required DLLs), the server updated, a CHANGELOG section, the next pack
version built and uploaded on the owner's word.

## How it will be tested

| Check | Covers | Rig |
|---|---|---|
| Off-game harness | A14 to A20 and A35 to A37 through `CaptureMath`; file version 8 and older files; record 4 read by a protocol 3 reader; rule cleaning A2 to A5 | `tests/TerritoryTests.csproj` (8,569 checks today) |
| Reference check | both DLLs against the 1.0.32 client and server sets | `libs-Tools/refcheck` |
| Server smoke | both mods load on a dedicated server; an outpost survives a restart with its holder and lock | each mod's `tools/server-smoke.ps1` |
| Client autotest | one guilded player takes an unheld outpost; the bar, the notices, building as holder | `tests/autotest-win` plus Guilds in the test profile; owner's go first |
| Two players | contested, defended, taken from a holder | by hand; NOT ASSESSED until played |
| Art audit | triangles, sizes, slots, UVs, colliders, measured per asset | before each owner approval |

## Open questions for the owner

1. ~~The mod's name, own hammer tab~~ Answered 2026-12-06: "GuildyMcWarface" (confirmed by the owner); "Their own tab" (B17).
2. ~~Guildless players~~ Answered 2026-12-06: "Anyone" (A41).
3. ~~Admins in the circle~~ Answered 2026-12-06: "Not in god or ghost mode" (A46).
4. Defaults: 5 minutes to take (answered: "5 minutes") and a 45 minute lock (answered). Still open: the 12 m circle and
   one attacker being enough.
8. New, from the answers: the two points at the end of A-10, and ~~whether the folder `Outposts` is renamed~~ (renamed 2026-12-06) to match the
   mod's name.
5. ~~Offline taking~~ Answered 2026-12-06: "a defender must be online" is in from the start (A35 to A38). Its three
   defaults are still open: one defender online is enough, 15 minutes of grace after the last one leaves, 7 days until
   an absent guild's outpost can be taken.
6. ~~Installing Blender~~ Answered 2026-12-06: yes; 5.3.0 is installed.
7. ~~Where tent colour comes from~~ Answered 2026-12-06: "Guild colour" (B16).
