# Changelog

## [0.4.0] - Two Sides

Two new parts, both off until the server switches them on. A server that changes no setting plays exactly as before. Install on the server and every player:
a 0.3.0 game is refused by a 0.4.0 server.

### Added
- **Two-sides mode** (`4 - Two Sides / Enabled`). Two fixed guilds, and two portals to choose between: walk through one and you belong to that side.
  - The side belongs to your account, so every character of yours is on it.
  - Each portal burns in its side's colour and has a sign beside it that tells you what it does for you.
  - The sides stay even: a portal shuts while its side leads by too many players, counted over the last days. Your own portal always lets you through.
  - No bed yet? You wake at your side's home. The name over a player's head has the colour of their side.
  - The server alone manages the two guilds: no making, leaving or kicking, everybody an ordinary member.
  - The two portals are the only ones in the realm (a setting).
  - An admin sets the portals and homes on the spot, or a file does it for a whole season. A new season keeps everything of the last one in an archive.
  - Needs the Guilds mod.
- **War quests** (`5 - War Quests / Enabled`). Take outposts, found them, find hidden camps, clear a territory, paid in coins. Needs TerroritySmellatory and
  QuestyMcTreasureface on the server, and the server's own words in a file: the mod ships none.
- **The season's points** (`6 - Season Points`), in two-sides mode, from a file: passes and outposts, placed once per season with a ready-made camp.
  - A pass can only be taken while enough players of both sides are on, and it goes back to nobody every few hours, each on its own clock.
  - The side that holds fewer points takes them faster.
  - Needs TerroritySmellatory 0.7.4 or newer.
- Five commands for admins: `gmw_sides`, `gmw_portal`, `gmw_home`, `gmw_side`, `gmw_season`.
- Fifteen new lines in all ten languages (machine translations, as before).

### Changed
- JsonDotNET is a dependency now (for the server's files).

## [0.3.0] - A Camp That Keeps Its Kit

Storage and cooking in camp. Built against Valheim 1.0.32 (network version 42). Install on the server and every player, as
before: a 0.2.0 game is refused by a 0.3.0 server.

### Added
- **The weapon rack holds real weapons and shields.** Hang the weapon or shield you hold with Use, or an item from the hotbar;
  Use on a hung item takes it down. It keeps them while you are away, and drops them if it is broken. One-handed weapons and
  tools (sword, axe, mace, club, knife, pickaxe, torch) hang head down from the pegs of the top rail; spears, atgeirs, bows,
  crossbows and staffs stand in the bays, leaning on the rail; shields hang face out at the ends.
- **The server decides.** A hang or a take is asked of the server over your own connection. It checks that you stand within
  6 m, the slot, the item, and the wards round the rack, read from the world's own data (and TerroritySmellatory's
  territories, when that mod is installed), then writes the rack and answers. An item leaves your bag first and comes back if
  the server refuses or does not answer.
- **Camp Spit.** The game's cooking station with a small fire of its own, burning its own wood: no smoke, so it cooks inside a
  tent, and it warms you and counts as a fire for resting, like a campfire. Step into it and it burns you, as a campfire does; it never burns the tent. Two server settings: `3 - Camp Spit / MaxWood` (10) and `SecondsPerWood` (2000).
- Eighteen new or changed lines in all ten languages (machine translations, as before).

### Changed
- The weapon rack is no longer "for show": its old words are replaced in every language.

### Fixed
- **A tooltip no longer outlives its window.** The cloth painter clears IMGUI's one shared tooltip before it draws, so a tip
  left by another window (or by the painter before it closed) is not drawn again while the mouse rests (the studio's menus
  rule 7, amended 2026-12-13).

## [0.2.0] - The Standard of an Outpost

Support for the capture rule of TerroritySmellatory 0.7.0. Built against Valheim 1.0.32 (network version 42). Install on the
server and every player, as before. TerroritySmellatory is a separate, optional mod: the two share only the keys written on the
standard, with no reference to each other. In a world without it, a standard behaves exactly as in 0.1.0.

### Added
- **A standard the server planted works like one you built.** The capture rule's server authors the standard itself, at an
  outpost and after every capture, with no builder and no health saved on it. It wakes with the `Health` setting, shows the
  colour written on it, recolours the cloth round it, and never fails for want of a builder.
- **The standard says whose it is.** With the capture rule, its hover text gains the name of the holder and, while it cannot be
  harmed, why: it was taken recently, or its holders are away.
- **The holder may paint.** The player the server names as an outpost's holder can open the cloth painter on its standard and on
  the cloth pieces that follow it. An outpost's own standard is its holder's alone to paint (and an admin's): whoever built it
  first keeps no right once somebody else holds the outpost. The cloth round it stays its builder's too. The owner of the piece
  checks again before it writes, with the same rule. The painter is still for players without a guild, and
  `5 - Painter / Enabled` still shuts it.
- **An outpost's standard gives nothing back when it falls.** The capture rule's server plants a standard for free after every
  capture, and the game drops a third of a piece's cost for a piece no player placed: two sides trading an outpost would have
  printed iron and trophies. A founder's own standard is spent the same way once it has founded an outpost. A standard in a
  world without the capture rule drops what it did in 0.1.0.
- **A holder's own design goes up by itself.** When the local player holds an outpost whose standard wears no design, and has a
  design of their own saved from the painter, it is put on the standard once, through the painter's own checked path (up to
  three tries if the owner does not answer).
- **Five new lines of text in ten languages** (the hover lines and a message for a player who may not paint an outpost's piece).
  The nine translations are machine translations until native speakers correct them.
- **Server self-test**: a standard authored the way the capture rule's server authors it is woken and checked for its health, its
  colour, who may paint it, its hover lines and the holder's design (13 checks, run by `tools/server-smoke.ps1`).

### Notes
- No new setting: the 32 settings of 0.1.0 are the same, and every one is still the server's.
- The holder is the server's word. This mod reads it from the standard and never writes it.

## [0.1.0] - A War Camp in Your Colours

The first version. Built against Valheim 1.0.32 (network version 42). Install on the server and every player.

### Added
- **Twelve war-camp build pieces**, made for this mod and built at a workbench from vanilla materials: Outpost Standard,
  Palisade Wall, Palisade Gate, Watch Platform, Spike Barricade, War Tent, Command Tent, Bedroll, Supply Cache, Weapon
  Rack, Signal Brazier and Pennant Line. They sit under their own **War Camp** entry in the hammer's Categories list, and
  under the usual entries as well.
- **Vanilla underneath.** The gate is a door, the bedroll a bed, the supply cache a chest (6 x 4 slots) and the brazier
  a fire. Walls, gate and platform snap to the building grid. A bedroll inside either tent counts as sheltered.
- **Guild colours.** With the Guilds mod, tent canvas, the cache's tarp, the bedroll's groundsheet, the pennants and the
  standard's banner take the colour of their builder's guild when built. With no guild they take the server's default
  colour, oxblood.
- **The outpost standard.** Cloth pieces within 30 m of a standing standard show the standard's colour and follow it
  when it changes. The standard has 20,000 health and a mid-game cost; the server can keep it out of the hammer.
- **The cloth painter.** A player with no guild designs their own cloth: ten patterns, two colours, an emblem with its
  own colour and size. Use on a standard, tent or pennant line; Shift + Use on a bedroll or supply cache.
- **Every setting is the server's**: 32 settings, all synced and locked to admins, among them each piece's health and
  cost, the standard's health, the outpost's radius and the painter's switch. The mod has no local setting.
- **Ten languages**: English, German, French, Spanish, Portuguese (Brazil), Russian, Polish, Chinese (Simplified),
  Korean and Japanese. The nine non-English languages are machine translations until native speakers correct them. Fix
  a word or add a language with a `.json` file under `BepInEx/config/GuildyMcWarface/Translations/<Language>/`.

### Notes
- The watch platform's ladder lifts a player from its foot onto the deck. It is worked out for level ground; where the
  ladder's foot is lower than the tower it can fall short. `WatchPlatformLadderBoost` tunes it.
- Each piece's default health is 1.25 times the first test build's; the vanilla piece each is measured against, and the
  multiplier, are in the README's Ledger.
