# Changelog

## 0.1.0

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
