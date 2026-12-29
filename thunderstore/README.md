# Personnel - Custom NPCs for Schedule I

> 🛟 **Need help or found a bug?** Get support at [support.doodesch.de/personnel](https://support.doodesch.de/personnel).

> 🕕 **Updates on Thunderstore:** To avoid flooding Thunderstore with small releases, I upload there at most once a day, so it can be a bit behind. If you want the newest version right away, get it from [Nexus Mods](https://www.nexusmods.com/schedule1/mods/2275) or [GitHub](https://github.com/DooDesch-Mods/ScheduleOne-Personnel/releases/latest).

📖 **API documentation:** [docs.doodesch.de/mods/personnel/api/](https://docs.doodesch.de/mods/personnel/api/)

> **The NPC framework for Schedule I.** NPC packs are plain folders - spawn points, daily schedules,
> customer/dealer economy, relationships, contacts - and Personnel spawns them as real S1API NPCs:
> networked, saved, walking their routines. Since 2.0, no mod code needed at all.

![Version](https://img.shields.io/badge/version-2.9.11-blue)
![Game](https://img.shields.io/badge/game-Schedule%20I-purple)
![MelonLoader](https://img.shields.io/badge/MelonLoader-0.7.3+-green)
![S1API](https://img.shields.io/badge/S1API-required-orange)
[![Discord](https://mods.doodesch.de/img/badge.svg)](https://mods.doodesch.de) [![Polyfill](https://polyfill.doomods.com/badge/personnel.svg)](https://polyfill.doomods.com/mod/personnel)

[![MLVScan Personnel.dll](https://mlvscan.com/attestations/att_NQpsdL0wo77sZyuidDdJvACW/badge.svg)](https://mlvscan.com/attestations/att_NQpsdL0wo77sZyuidDdJvACW)

![A pack NPC next to the car he drove across town](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-Personnel/main/docs/img/header.jpg)

## What it does

- **NPC mods without code.** A pack's `manifest.json` can carry everything: spawn point and region,
  a daily schedule (walk routes, buildings, seats, vending machines, slot machines, dialogue spots,
  car trips), customer, dealer or supplier economy, a police officer role, inventory, relationships and contact presentation. Set
  `"autoRegister": true` and Personnel spawns the NPCs as real world NPCs on its own.
- **Real S1API NPCs, not props** - prefab, networking, save/load and mugshot handled by S1API, the
  same machinery hand-coded NPC mods use.
- **Replace a town NPC.** A pack entry with `"replaces": "benji_coleman"` gives that town NPC its
  look, clothing, voice and role values; name, routine, home, contacts and save data stay. Works for
  customers, dealers, suppliers, police and townsfolk, not for story NPCs. Remove the pack and the
  NPC is back to normal.
- **Physical or contact-only.** Most roster NPCs can stay phone contacts (near-zero cost); only the
  ones that should walk the world are physical. Big packs stay fast, also on Steam Deck.
- Deep appearance: body, skin, hair, face, eyes, eyebrows, clothing, accessories and custom PNG
  layers (e.g. tattoos). Design packs live in-game with **Personify**.
- **Coordinates from the console.** The game shows none, so `personnel pos 07:30` hands you a
  finished `walkTo` action for the spot you are standing on, `personnel spawn` a full spawn block,
  and `personnel route` collects a whole day's route. Everything lands on your clipboard.
- Stable, save-safe NPC ids with rename escape hatches (`packId`, `saveId`).

## Screenshots

![Benji Coleman replaced by a pack](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-Personnel/main/docs/img/replace-after.jpg)

![A pack NPC driving his own car through town](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-Personnel/main/docs/img/driving.jpg)

## Requirements

- **Schedule I** (IL2CPP) with **MelonLoader 0.7.3+**.
- **S1API 3.3.0+** (pulled in as a dependency).

## Using it

Install Personnel plus any NPC pack or NPC mod that depends on it. Packs live in
`UserData/Personnel/Packs/<PackName>/`; on startup the log lists each pack with its NPC ids and how
many were auto-registered. In co-op, everyone needs the same packs installed - the same rule as for
mods.

Want a template? Set **`LoadExamplePack`** to `true` (`UserData/MelonPreferences.cfg` under `Personnel_01_Main`) and restart - a small example pack is
dropped into `Packs/Examples`, including an NPC with a spawn point and daily schedule to copy.

## For pack authors and developers

Every manifest block (spawn, schedule, customer, dealer, inventory, relationships, contact) is
documented on the
[Pack Format wiki page](https://github.com/DooDesch-Mods/ScheduleOne-Personnel/wiki/Pack-Format).
Mods can still bring pack NPCs in with one tiny subclass:

```csharp
public sealed class PaleNpc : Personnel.PersonnelNpc
{
    protected override string DefId => "examples_pale";
}
var npc = new PaleNpc();   // spawns a fully networked, saved S1API NPC from the pack definition
```

Full pack format, API reference and examples on
[GitHub](https://github.com/DooDesch-Mods/ScheduleOne-Personnel).

## Settings

- `LoadExamplePack` (default `false`) - drop the bundled example pack on disk as a template.
- `EnableAutoRegister` (default `true`) - kill switch for pack auto-registration.

Editable in `UserData/MelonPreferences.cfg`.

## Community

[![DooDesch Mods on Discord](https://mods.doodesch.de/img/card.svg)](https://mods.doodesch.de)

Join the DooDesch Mods Discord: update pings, polls on what comes next, and playtests of new mods.

## License

DooDesch API License - build on the API, do not copy the code. See [LICENSE.md](https://github.com/DooDesch-Mods/ScheduleOne-Personnel/blob/main/LICENSE.md).

This mod is written with help from generative AI tools (Anthropic Claude, OpenAI Codex).

If you have fun with it, a like on the [Thunderstore page](https://thunderstore.io/c/schedule-i/p/DooDesch/Personnel/) really helps other people find it (thumbs up next to Download, you need to be logged in) - ty either way, and lemme know if anything breaks or you've got ideas
