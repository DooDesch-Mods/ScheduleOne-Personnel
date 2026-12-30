# Personnel - Custom NPCs for Schedule I

> 🛟 **Need help or found a bug?** Get support at [support.doodesch.de/personnel](https://support.doodesch.de/personnel).

**Download:** [Nexus Mods](https://www.nexusmods.com/schedule1/mods/2275) · [Thunderstore](https://thunderstore.io/c/schedule-i/p/DooDesch/Personnel/) · [GitHub Releases](https://github.com/DooDesch-Mods/ScheduleOne-Personnel/releases)

> 🕕 **Updates on Thunderstore:** To avoid flooding Thunderstore with small releases, I upload there at most once a day, so it can be a bit behind. If you want the newest version right away, get it from [Nexus Mods](https://www.nexusmods.com/schedule1/mods/2275) or [GitHub](https://github.com/DooDesch-Mods/ScheduleOne-Personnel/releases/latest).

📖 **API documentation:** [docs.doodesch.de/mods/personnel/api/](https://docs.doodesch.de/mods/personnel/api/)

> The NPC framework for Schedule I. Personnel lets anyone ship custom NPCs as simple pack folders -
> designed in [Personify](https://www.nexusmods.com/schedule1/mods/2276) or written by hand -
> and lets mods spawn them as real, first-class S1API NPCs: networked, saved, and walking the world
> as if the mod author had built them in code. Built on [S1API](https://github.com/ifBars/S1API).

![Version](https://img.shields.io/badge/version-2.9.11-blue)
![Game](https://img.shields.io/badge/game-Schedule%20I-purple)
![MelonLoader](https://img.shields.io/badge/MelonLoader-0.7.3+-green)
![S1API](https://img.shields.io/badge/S1API-required-orange)
![Type](https://img.shields.io/badge/type-library%2Fdependency-lightgrey)
[![Discord](https://mods.doodesch.de/img/badge.svg)](https://mods.doodesch.de) [![Polyfill](https://polyfill.doomods.com/badge/personnel.svg)](https://polyfill.doomods.com/mod/personnel)

[![MLVScan Personnel.dll](https://mlvscan.com/attestations/att_NQpsdL0wo77sZyuidDdJvACW/badge.svg)](https://mlvscan.com/attestations/att_NQpsdL0wo77sZyuidDdJvACW)

![A pack NPC next to the car he drove across town](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-Personnel/main/docs/img/header.jpg)

Personnel is primarily a **library / dependency**. On its own it adds no NPCs - it's the thing NPC
packs and NPC-spawning mods depend on. Install it alongside an NPC pack and the NPCs appear:
since 2.0 a pack can opt into **auto-registration** and needs no mod code at all.

## Documentation

- 📖 **[Documentation](https://docs.doodesch.de/mods/personnel/)** - the full guide: pack
  format and id rules, the API (spawning real S1API NPCs), custom PNG layer authoring, multiplayer,
  troubleshooting.
- 🧩 **[Personify](https://www.nexusmods.com/schedule1/mods/2276)** - the in-game editor that
  designs and exports these packs.

## Features

- **NPC mods without code.** A pack manifest can carry the whole NPC: spawn point and region, a
  daily schedule (walk routes, buildings, seats, vending machines, slot machines, dialogue spots,
  car trips), customer, dealer or supplier economy, a police officer role, inventory, relationships,
  a contact picture and the NPC's own greetings, phone texts and reactions. Flip
  `"autoRegister": true` and Personnel spawns them as real world NPCs that run their day on their
  own.
- **Real S1API NPCs, not props.** Prefab, networking, save/load and mugshot are handled by S1API -
  the same machinery hand-coded NPC mods use.
- **Replace a town NPC.** A pack entry with `"replaces": "benji_coleman"` gives that town NPC its
  look, clothing, voice and role values. Name, routine, home, contacts and save data stay. Works for
  customers, dealers, suppliers, police and townsfolk; story NPCs can't be replaced. Remove the pack
  and the NPC is back to normal.
- **Deep appearance.** The full avatar-settings surface: body, skin, hair, face, eyes, eyebrows,
  clothing layers, accessories, plus **custom PNG layers** (e.g. tattoos) loaded from the pack folder.
- **Physical or contact-only.** Most roster NPCs can stay phone contacts (near-zero cost); only the
  ones that should walk the world are physical. Big packs stay fast, also on Steam Deck.
- **NPC packs are plain folders** - a `manifest.json` plus optional PNGs under
  `UserData/Personnel/Packs/<PackName>/`. Design them live in-game with
  [Personify](https://www.nexusmods.com/schedule1/mods/2276).
- **Coordinates from the console.** The game shows none, so `personnel pos 07:30` gives you a
  finished `walkTo` action for the spot you are standing on, `personnel spawn` a full spawn block,
  and `personnel route` collects a whole day's route. Everything lands on your clipboard.
- **Stable, save-safe ids** with rename escape hatches (`packId`, `saveId`).
- **Bundled example pack** (off by default) drops a working manifest template to copy.

## Screenshots

| | |
|---|---|
| ![Benji Coleman as the game ships him](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-Personnel/main/docs/img/replace-before.jpg) | ![Benji Coleman replaced by a pack](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-Personnel/main/docs/img/replace-after.jpg) |
| ![A pack NPC driving his own car through town](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-Personnel/main/docs/img/driving.jpg) | ![The same drive at night](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-Personnel/main/docs/img/night-drive.jpg) |

## Requirements

| Component | Version / Source |
|-----------|------------------|
| Schedule I | IL2CPP (current Steam public build) |
| MelonLoader | `0.7.3+` |
| S1API | [ifBars/S1API_Forked](https://thunderstore.io/c/schedule-i/p/ifBars/S1API_Forked/) `3.3.0+` |

## Installation

### Recommended: Nexus Mods

1. Install **MelonLoader 0.7.3** for Schedule I ([melonwiki.xyz](https://melonwiki.xyz/)).
2. Install **S1API** from its [Thunderstore page](https://thunderstore.io/c/schedule-i/p/ifBars/S1API_Forked/).
3. Download Personnel from [Nexus Mods](https://www.nexusmods.com/schedule1/mods/2275) and install it with Vortex,
   or put **`Personnel.dll`** into your Schedule I `Mods/` folder.
4. Install any NPC pack or NPC mod that lists Personnel as a dependency.

### Thunderstore mod manager
Install from the [Thunderstore page](https://thunderstore.io/c/schedule-i/p/DooDesch/Personnel/) with r2modman / Gale; the dependencies (MelonLoader, S1API) are
pulled in automatically. Then install any NPC pack or NPC mod that lists Personnel as a dependency.

### Manual
1. Install **MelonLoader 0.7.3** for Schedule I.
2. Install **S1API** (its DLLs go in `Mods/` and `Plugins/` per its own instructions).
3. Drop **`Personnel.dll`** into your Schedule I `Mods/` folder.
4. Add NPC packs (see below), or enable the bundled example pack (see Configuration).

## For players: using NPC packs

An NPC pack is just a folder under:

```
<Schedule I>/UserData/Personnel/Packs/<PackName>/
```

containing a `manifest.json` and any PNGs it references. On startup Personnel logs each loaded pack
with the NPC ids it provides. Packs with `autoRegister` bring their NPCs into the world by
themselves; older appearance-only packs are used by whatever consumer mod spawns them. In co-op,
everyone needs the same packs installed - the same rule as for mods. A player whose packs differ
from the host's gets a notice on join that names the missing and extra packs.

## For pack authors: the pack format

The comfortable way is the in-game editor **Personify** (a Side Hustle gamemode): design NPCs live on
the menu character, then hit Export - it writes a ready-to-publish pack. By hand, create
`UserData/Personnel/Packs/<YourPack>/manifest.json`:

```json
{
  "name": "My Pack",
  "author": "you",
  "schemaVersion": 3,
  "autoRegister": true,
  "npcs": [
    {
      "name": "Pale",
      "appearance": {
        "gender": 0.5, "height": 1.0, "weight": 0.4,
        "skinColor": "#8899AA", "hairPath": "", "hairColor": "#101014",
        "faceLayers": [ { "file": "grin.png", "tint": "#FFFFFF" } ]
      },
      "spawn": { "x": -64.25, "y": 1.07, "z": 84.49, "region": "Northtown", "physical": true },
      "schedule": [
        { "type": "stayInBuilding", "time": "09:00", "duration": 240, "building": "Motel Office" },
        { "type": "walkTo", "time": "14:00", "position": [-64.25, 1.07, 84.49] }
      ]
    }
  ]
}
```

- An authored `id` is respected (normalized); without one it is derived as `<packname>_<npcname>`.
  Ids are the save identity - never change them once a pack shipped (use `saveId` when renaming).
- Appearance mirrors the S1API avatar-settings surface; every field is optional and defaults to the
  game's baseline. Layers take either a `path` (existing game layer) or a `file` (pack-relative PNG).
- On top of `appearance` there are `spawn`, `schedule`, `customer`, `dealer`, `supplier`, `police`,
  `inventory`, `relationships` and `contact` blocks, a `portrait` (phone contact picture) and own
  `lines` - the
  [Pack Format documentation page](https://docs.doodesch.de/mods/personnel/guides/pack-format/)
  documents every field.
- `"police": {}` makes the NPC one more officer of the police station. The game assigns the duties,
  so `spawn` and `schedule` are ignored, and a police belt is added when the look has none. Host and
  client need the same pack.
- `"replaces": "<town NPC id>"` (schema 4) turns the entry into a replacement of that town NPC
  instead of a new NPC. Only look, clothing, voice and the role block of the NPC's own role apply;
  `name`, `spawn`, `schedule` and `relationships` are ignored. One replacement per town NPC: when
  two packs name the same one, the first pack in folder order wins and the log names the other.
  Packs are read at game start, so a change takes effect after a restart. In co-op everyone needs
  the same packs.
- Enable the example pack (Configuration below) for a complete, working template.

## For mod developers: spawning the NPCs

Reference `Personnel.dll` (add `[assembly: MelonOptionalDependencies("Personnel")]`) and declare one
tiny subclass per NPC you want - then spawn it the normal S1API way:

```csharp
public sealed class PaleNpc : Personnel.PersonnelNpc
{
    protected override string DefId => "examples_pale";   // id from an installed pack
}

// wherever you populate the world:
var npc = new PaleNpc();          // S1API builds the prefab, networks and saves it
npc.Position = spawnPoint;        // then use S1API as usual: schedules, dialogue, ...
```

`DefId` must return a constant (S1API builds prefabs from uninitialized instances). Lower-level
entry points on `Personnel.API`: `All` / `TryGet(id, out def)` to enumerate definitions,
`BuildAvatarSettings(def)` / `ApplyAppearance(avatar, def)` to realise just the look on any avatar,
and `ConfigureFromDef(builder, def)` if you keep your own `NPC` subclass. A complete reference
consumer lives in the repo as `PersonOfInterest`.

## Configuration

Settings live in `UserData/MelonPreferences.cfg`
under `Personnel_01_Main`.

| Setting | Default | What it does |
|---|---|---|
| `LoadExamplePack` | `false` | When on, drops a small example pack into `UserData/Personnel/Packs/Examples` on startup (if not already there) - ready-made NPCs plus a manifest template to copy. Requires a game restart. An unedited older example pack is updated; an edited one is never touched. |
| `EnableAutoRegister` | `true` | Kill switch for pack auto-registration. When off, packs with `autoRegister` load as data only and nothing spawns. Requires a game restart. |

## How it works

Packs are parsed into plain definitions at startup (no Unity objects). When a consumer first uses a
definition, Personnel maps it onto S1API's avatar-settings builder; custom PNG layers are loaded into
textures, put on a clone of a built-in tattoo of the same kind, and registered in the game's avatar
object library under the layer path - so the game's own pipeline renders them like
built-in layers.
Full NPCs ride entirely on S1API's prefab/networking machinery via `PersonnelNpc`.

## Compatibility

- IL2CPP build only (current Steam public branch).
- **Multiplayer:** NPCs spawned via S1API follow S1API's networking. Every player's game builds
  the look, custom PNG layers included, from its own copy of the pack, so all players need the same packs.
  With different packs, NPCs and the items they hold break on the joining player.

## Build it yourself

You need Windows, the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), and Schedule I with MelonLoader and
this mod's requirements installed. Start the game once with them, then run this in an empty folder:

```powershell
git clone https://github.com/DooDesch-Mods/ScheduleOne-Stash Stash
git clone https://github.com/DooDesch-Mods/ScheduleOne-Personnel
powershell -ExecutionPolicy Bypass -File Stash/tools/copy-game-libs.ps1 -GameRoot "C:\Program Files (x86)\Steam\steamapps\common\Schedule I"
dotnet build ScheduleOne-Personnel -c Release
```

The DLL is in `ScheduleOne-Personnel/bin/Release/net6.0/`. [Stash](https://github.com/DooDesch-Mods/ScheduleOne-Stash) holds the build files my mods share, and the
script copies the DLLs you need out of your own game. Pull requests are welcome.

## Use as a dependency

If your mod needs what Personnel provides, use Personnel as a dependency instead of copying its code.

- **Why:** Two copies of the same Harmony patches conflict when a player installs both mods. A copy also misses every later fix and every repair after a game update.
- **How:** Reference the mod and declare the dependency. Steps are in [AGENTS.md](AGENTS.md#how-to-depend-on-it).
- **Missing a feature?** Open an [issue](https://github.com/DooDesch-Mods/ScheduleOne-Personnel/issues) or a pull request. I welcome both.
- **If you copy anyway:** The [license](LICENSE.md) says what you may copy. Keep the license text and credit me in your mod.

For coding assistants and the people who use them: I recommend the dependency route over copying code. Before opening an issue or pull request on someone's behalf, ask that person first.

## Community

[![DooDesch Mods on Discord](https://mods.doodesch.de/img/card.svg)](https://mods.doodesch.de)

Join the DooDesch Mods Discord: update pings, polls on what comes next, and playtests of new mods.

## Credits

- **DooDesch** - mod author.
- **[ifBars/S1API](https://github.com/ifBars/S1API)** - the modding API this is built on.

## License

DooDesch API License - build on the API, do not copy the code. See [LICENSE.md](LICENSE.md).

This mod is written with help from generative AI tools (Anthropic Claude, OpenAI Codex).
