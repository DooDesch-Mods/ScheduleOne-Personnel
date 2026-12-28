# Changelog

All notable changes to Personnel are documented here. This project adheres to
[Semantic Versioning](https://semver.org/).

## [2.9.11] - 2026-12-28

### Fixed

- NPCs visit the Cafe (now The Butter Box) and Chemical Plant A (now Koyama Chemical Company) again on game 0.4.8 and later.
- Dealers from packs say their own greeting before you hire them. They used to say "Hello boss".

## [2.9.10] - 2026-12-25

### Fixed

- Game 0.4.8: mod checkers no longer list Personnel as broken.

## [2.9.9] - 2026-12-23

### Added

- The log now names the NPC that cannot reach its destination, where it stands and where it wants to go.

## [2.9.8] - 2026-12-17

### Fixed

- The knock menu sizes and scrolls again when a building has many residents. It threw an error on every open.

## [2.9.7] - 2026-12-17

### Fixed

- NPCs from a pack that sets no region now join the region of the people they know, so their lines show on the Contacts map.

### Changed

- The log warns when a pack connects two NPCs in different regions. The Contacts map draws no line for those.

## [2.9.6] - 2026-12-17

### Fixed

- Mod health checks no longer report Personnel as broken.

## [2.9.5] - 2026-12-14

### Fixed

- Pack dealers (Personify, NPC Vault) keep the cash they held when you saved. They started every session with $0.

## [2.9.4] - 2026-12-09

### Fixed

- The game no longer crashes on startup with some other mods installed.

## [2.9.3] - 2026-12-07

### Fixed

- Knocking on a door lists every resident, not only the first five. Past ten the list scrolls.

## [2.9.2] - 2026-12-07

### Fixed

- Locked pack dealers (NPC Vault, Personify) show their signing fee and cut when spoken to and can be hired.
- Personnel's changes to the game no longer get applied twice.

## [2.9.1] - 2026-12-07

### Added

- Ready for game update 0.4.8 (also runs on 0.4.7).
- Texts follow the game language: German, French, Spanish, Italian, Portuguese, Japanese and Chinese. `DooDesch/Language` in the preferences overrides it.

## [2.8.3] - 2026-12-04

### Fixed

- The game no longer crashes now and then when a custom NPC texts you for the first time or you open their chat.

## [2.8.2] - 2026-11-23

### Fixed

- Deal requests by text keep their Accept, Counteroffer and Reject buttons after loading a save with other custom NPCs installed.

## [2.8.1] - 2026-11-19

### Fixed

- Pack NPCs without a spawn position now start at the first place of their routine instead of behind the gas mart.

## [2.8.0] - 2026-11-17

### Added

- Co-op: a player whose NPC packs differ from the host's gets a notice on join that names the missing and extra packs.

## [2.7.0] - 2026-11-09

### Added

- Hostile NPCs: a pack can make an NPC attack players on sight, with the weapon the pack picks.

### Fixed

- The Aggression setting now reaches the NPC. Aggressive NPCs fight back when you annoy, hit or pickpocket them.

### For mod authors

- `behavior.hostile: true` attacks any player the NPC sees (25 m), with at least 3 s between fights. Host only.
- `behavior.weapon`: `fists` (default), `baton`, `brokenbottle`, `knife`, `m1911`, `m1911_gold`, `pumpshotgun`,
  `revolver`, `taser` or an `Avatar/Equippables/...` path.
- An unknown `behavior.weapon` name logs a warning, and the NPC fights with fists.
- `extensions.backrooms.hostile` stays Backrooms-only and does not make an NPC hostile in the normal world.

## [2.6.2] - 2026-11-06

### Fixed

- Map markers of pack NPCs show the NPC's name on hover instead of "PoI Main Text".
- Pack customers whose connections all point to NPCs missing from your game no longer stay locked forever. They start
  unlocked, and the log names the missing NPCs.
## [2.6.1] - 2026-11-05

### Fixed

- Pack NPCs no longer cancel their own route every frame, which flooded the log with "NPC walk to location not
  successful" and made every NPC in town wait longer for a path.
- NPCs without a body (`spawn.physical: false`) no longer run their schedule. They walked off the map and filled the
  log with "NPC is not on navmesh".

### For mod authors

- A `walkTo` position off walkable ground makes the NPC stop short and retry every frame. Put schedule points on
  paths and floors that town NPCs can reach.

## [2.6.0] - 2026-11-05

### Added

- A pack NPC can replace a town NPC (customer, dealer, supplier, police, townsfolk). It takes the new look, clothing,
  voice and role values and keeps its name, routine, home and contacts.
- Remove the pack and the town NPC is back to normal. Story NPCs can't be replaced. In co-op all players need the
  same packs.

### For mod authors

- Manifest `schemaVersion: 4` adds `"replaces": "<town NPC id>"`. One replacement per NPC; with two, the first pack
  in folder order wins and the log names the other.
- `UserData/Personify/World/templates.json` lists the town NPCs as templates, written on every save load.
- `CardsApi.SetReplacement` points an installed card at a town NPC or back to a new NPC.

## [2.5.4] - 2026-11-04

### Fixed

- A schedule step whose seat or building the game doesn't have now logs a warning with the NPC and the path. Before,
  the NPC just stood still and the log said nothing.

## [2.5.3] - 2026-11-03

### Fixed

- The free sample of a locked pack customer is no longer greyed out in early game. Without a set region they counted
  as Downtown; now they take the region they live in.
- Packs renamed to `<name>.parked-perf` in the Packs folder no longer load. Rename them back to turn them on.

## [2.5.2] - 2026-11-03

### Fixed

- In co-op, clients can complete scheduled deals with pack customers. Before, the customer never offered the handover
  on a client. Host and clients need 2.5.2.

## [2.5.1] - 2026-11-02

### Changed

- Thunderstore and Nexus Mods may now review the mod files: the license names their package review as an exception.

## [2.5.0] - 2026-11-02

### Added

- A pack NPC with `"police": {}` joins the police station as one more officer. The game assigns patrols,
  checkpoints and chases; `spawn` and `schedule` are ignored.
- A police belt is added when the look has none. Everything else in the look stays.

### Known issues

- From far away the officer shows a vanilla officer's picture until you come closer.
- In co-op, host and clients need the same pack.

## [2.4.6] - 2026-11-01

### Fixed

- NPCs stop throwing errors when a schedule sends them into a building they cannot enter, like the Pawn Shop. The
  step is skipped and named in the log.

## [2.4.5] - 2026-10-31

### Fixed

- NPCs from packs no longer hang sideways in the air and stand still after you load a save from the menu.

## [2.4.4] - 2026-10-31

### Fixed

- Personnel loads with MLVScan again. MLVScan 2.1.7 disabled it for a hidden PowerShell window behind Personify's Test
  button, which also took Personify and NPC Cards down.

## [2.4.3] - 2026-10-31

### Fixed

- Installed cards converted from another mod now list their original author. Cards installed earlier show it after
  the next install.

## [2.4.2] - 2026-10-31

### Fixed

- Big heads, tiny heads, missing heads and hidden faces from NPC packs now show on NPCs in the world. They worked
  only in the editor.
- Custom body pictures on NPCs draw in their list position again. They no longer vanish under underwear or clothing.

## [2.4.1] - 2026-10-30

### Fixed

- NPCs from cards and packs wear their shirts and trousers again. Many walked around in underwear.

## [2.4.0] - 2026-10-29

### Added

- NPC cards: install NPCs from NPC Vault (personify.doomods.com) or from card images in `UserData/Personnel/Import`.
- Console: `personnel cards` lists installed cards, `personnel card import` and `personnel card remove` add and
  remove one, `personnel connect` links the game to your NPC Vault account.

### For mod authors

- `CardsApi` lists, installs and removes cards, browses NPC Vault, links a device and uploads. NPC Cards and
  Personify use it.

## [2.3.0] - 2026-10-29

### Added

- Pack NPCs can be suppliers: they sell seeds and other goods by phone and drop them off like the game's own
  suppliers.
- Pack NPCs can carry their own contact picture in the phone.
- Pack NPCs can say their own lines: greetings, phone messages and answers. Lines a pack leaves out stay the
  game's.

### For mod authors

- Manifest `schemaVersion: 3` adds the `supplier` block, `portrait` (a PNG in the pack) and `lines`. Packs with
  schema 1 and 2 load unchanged. Format: the pack format guide on docs.doodesch.de.
- `UserData/Personify/World/npcs.json` lists every NPC of the loaded save (id, name, region, role, source).
- `Personnel.Testing.LaunchMarker.Write(saveSlot, npcId)` loads that save on the next start and puts the player
  next to the NPC; `RestartGame()` restarts the game for it.

## [2.2.3] - 2026-10-21

### Fixed

- The example NPC Errand Eddie shows up in Northtown and works at the Motel Office. Before, he never spawned in
  the world.
- Custom NPCs no longer turn into a flat grey figure when you load a second save without restarting the game.

### Changed

- With `LoadExamplePack` on, an unchanged example pack from an older version is updated. One you edited is kept.

## [2.2.2] - 2026-10-16

### Fixed

- Customers made in Personify can buy again and no longer freeze facing you after a deal attempt.

### Changed

- A customer with connections starts locked and opens with a free sample, like vanilla customers.

## [2.2.1] - 2026-10-15

### Fixed

- Custom tattoos and face layers from packs show on NPCs again on game 0.4.7.
- A pack car without a position spawns where its NPC starts, not at the edge of the map.

### Changed

- Needs S1API 3.2.1, up from 3.1.1. Update it along with the mod.

## [2.2.0] - 2026-08-13

### Fixed

- An NPC whose pack sets only a skin colour gets matching eyelids. They fell back to the default tan, which
  read as pale lids on any dark skin.
- Face layers are placed the way the game reads them: the mouth first, the facial hair second. A pack that
  listed them in another order had a detail layer drawn in the hair colour.
- Face layers past the fifth are dropped and named in the log. They used to overwrite the facial hair instead.
- Body layers past the eighth are dropped on the S1API prefab path too. Only the runtime path had that
  ceiling, so a prefab NPC lost a garment with nothing said.

## [2.1.1] - 2026-08-01

### Changed

- Runs on Schedule I 0.4.6f11.
- Needs S1API 3.1.1, up from 3.0.5. Update it along with the mod.

## [2.1.0] - 2026-07-30

Writing a schedule meant guessing coordinates, because the game shows none anywhere. Now the console
hands them to you.

### Added

- Dev-console commands for pack authors (console has to be enabled in Settings):
  - `personnel pos [HH:MM]` - the spot you are standing on, as `[x, y, z]` or as a finished `walkTo`
    action for that time.
  - `personnel spawn` - the same spot as a `spawn` block, with `rotationY` and `region` filled in.
  - `personnel route HH:MM` - collects a step per stop in `UserData/Personnel/route.json`;
    `personnel route show` prints the block ready to paste into `"schedule": [ ... ]`, `clear`
    starts over.
  - `personnel npcs [filter]` - loaded definitions, and where the physical ones are right now.
  - `personnel help` - the list.
- Results are copied to the clipboard and written to the MelonLoader log, with an in-game
  notification confirming the command ran.

## [2.0.0] - 2026-07-22

NPC mods without code: a pack manifest can now describe everything an NPC needs - where it spawns,
what it does all day, its economy role - and Personnel spawns it as a real world NPC on its own.

### Added

- `autoRegister` (pack level) / `spawn.auto` (per NPC): Personnel registers opted-in NPCs as real,
  networked, saved world NPCs with no consumer mod involved. A kill switch lives in the settings
  (`EnableAutoRegister`). Packs that already ship a consumer DLL are safe: a compiled NPC class for
  the same id always wins over the generated one.
- `spawn` grew `rotationY` (spawn yaw), `region` (now actually applied) and `physical`. Non-physical
  NPCs are phone contacts only - no world body, no pathing cost. Default: physical exactly when the
  NPC has a schedule.
- `schedule`: full daily schedules in the manifest - `walkTo`, `stayInBuilding`, `sit`,
  `useVendingMachine`, `useAtm`, `useSlotMachine`, `locationDialogue`, `locationAction`,
  `driveToCarPark`, `dealSignal`. Times are `"HH:MM"` strings.
- `relationships`: `delta`, `unlocked`, `unlockType`, `connections` (by NPC id).
- `customer`: the whole customer economy - spending, orders per week, preferred day/time, standards,
  direct approach, first sample, mutual relation requirement, call-police chance, dependence,
  affinities, preferred properties.
- `dealer`: type, cut, signing fee, home, completed-deals variable, quality tolerances. Definitions
  with a dealer block now get the proper dealer base prefab (previously manifest dealers were built
  on the civilian prefab).
- `inventory`: random cash range, startup items (with quantities), clear-each-night.
- `contact`: `mapMarker: false` removes the phone-map marker, `visible: false` (experimental) skips
  the contact unlock.
- `behavior.aggression`, `maxHealth` and `scale` are now actually applied to spawned NPCs.
- Id stability: an authored `id` in the manifest is respected (previously always derived from folder
  and name), `packId` pins the derivation prefix, and `saveId` lets a renamed NPC keep matching old
  saves. `schemaVersion` marks the manifest format (current: 2).
- Distant custom NPCs get a proper billboard impostor instead of a blank one (on S1API builds that
  support impostor configuration).

### Changed

- Pack and NPC registration order is now deterministic across machines - co-op peers agree on it.
- Contact unlock and map marker are unchanged by default but can be opted out per NPC.

## [1.1.0] - 2026-07-08

### Fixed

- Custom NPCs now show their real name in the phone Contacts app (previously "???") and can be found
  on the map. Personnel unlocks each spawned NPC's contact and gives it a map marker.
- Clothing no longer carries over from one spawned NPC to the next. The game clears only six of its
  eight avatar layer slots, so an NPC with more layers than that leaves a garment bound to the material
  for whoever is applied after it.
- A definition asking for more than eight body layers no longer loses one at random. The surplus is
  dropped deliberately, clothing first, and named in the log.

### Added

- Opt-in economy roles via a pack's `behavior.conversation`: `"customer"` or `"dealer"` makes the NPC
  a real customer or dealer, while the default `"none"` stays a plain, non-economy contact.
- `API.AddMapMarker(GameObject)` to add a map marker to any live custom NPC.

## [1.0.0] - 2026-07-06

Initial release.

### Added

- NPC pack loading from `UserData/Personnel/Packs/<PackName>/` (`manifest.json` + optional PNGs),
  with per-pack log lines listing the loaded NPC ids.
- Deep appearance definitions mirroring the S1API avatar-settings surface: body, skin, hair, face,
  eyes, eyebrows, clothing layers, accessories, and custom PNG layers loaded from the pack folder.
- Duplicate-proof NPC ids, always derived as `packname_npcname` (normalized); manifest `id` fields
  are ignored.
- `PersonnelNpc` base class: one tiny subclass per NPC turns a pack definition into a full S1API NPC
  (prefab, networking, save/load handled by S1API).
- Public API: `All`, `TryGet`, `Register`, `BuildAvatarSettings(def)`, `ApplyAppearance(avatar, def)`,
  `ConfigureFromDef(builder, def)`, `OnReloaded`, `Reload`.
- Bundled example pack (off by default, `LoadExamplePack`) with two NPCs as a copyable template.
- Mod Manager & Phone App settings integration.
