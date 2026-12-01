# Shadow (Tiste Edur / Hounds of Shadow)

**Faction id:** `shadow` · **Milestone:** M8 · **Role:** ambush and raids

D-R38 (2026-11-14) wrote this page before the roster, in the shape the content pins read, as teblor.md was in D-R36.
**The Shadow shipped with D44 (2026-11-30):** the files under `game/data/factions/shadow/` are this page's tables, cell for
cell, and the Shadow is the fourth faction of `common/factions.json`, playable in a skirmish by the player and by the
computer player. The content pins read the page against those files as they read the other factions' pages. Where the
design asks for something no loader field holds, the page says so next to it and lists it under "Schema gaps (D-R38)"
(G9-G14 are still open); the player-facing words and every shipped number are under "Owner review (D44, shipped)", and
the Producer's answers to the page's open questions under "Decisions (D-R38)" at the end.

## Lore hook

The realm of Shadow is a shattered warren of dusk, ruled from a throne of shadow and patrolled
by its Hounds: enormous, near-unkillable beasts that hunt in packs. Its mortal children are the
grey-skinned Tiste Edur, seafaring warrior clans whose sorcerers, the K'risnan, draw on the
fractured power of Emurlahn. Demons serve Shadow too: the long-limbed Aptorians stalk as its scouts.

## Playstyle

Hit-and-run and map control. Shadow forces vanish into forests, wait for the enemy to walk past,
and strike from stealth. Shadow Archers hold forest edges invisibly; Aptorian Stalkers raid and
scout; K'risnan Shadow-step whole squads onto exposed casters and siege; the Hounds of Shadow
run down anything that tries to flee. Head-on, in open ground, Shadow is ordinary or worse.

## Faction bonus: Children of Shadow

Non-siege units that stand **in or next to a forest cell** and haven't attacked or taken damage
for 3 s become **Stealthed**. Standard detection rules apply (detectors, and any enemy within
3 m). See [02 Stealth and detection](../02-game-design.md#stealth-and-detection).

The rule is built (M8-1, docs/03 "Implementation (M8-1)") and read as docs/01 "2026-11-14 (d)" and "(e)" settle it: "next
to a forest cell" is the unit's own cell or one of the 8 round it holding a standing tree; "taken damage" is any loss of
hit points (a hit that takes none does not count); the 3 s counts from the moment an attack lands or a cast resolves;
gathering is not attacking, so a Thrall chopping at a forest edge stays hidden. In `faction.json` it is exactly the block
docs/03 "For the data track (M8-1)" gives:

```json
"forestStealth": { "status": "stealthed", "delay": 3, "exceptSlots": ["siege"] }
```

`stealthed` is the shipped status (M4-5), the delay the 3 s above (its first balance fix is 5), and `siege` the Edur Ram's
slot. The Wraith needs no entry: a summoned unit is never hidden by the rule (and since M8-6 `"summoned"` may not be
written in the list: those names are the seven template slots).

## Faction upgrade: Wraith-binding

Age II, at the Blackwood Forge, 200 G / 150 W, 45 s. K'risnan Sorcerers gain **Summon Wraiths**. The ability names the tech
in its own `requires` (`["shadow_wraith_binding"]`, M8-6; gap G7, built): until Wraith-binding is researched a Summon Wraiths
order is turned down with nothing spent, and the computer player leaves the ability alone.

## Units

| Slot | Unit | Id | HP | Armor | Class | Attack | Type | CD | Range | Targets | Speed | Sight | Cost (G/W) | Pop | Train | Spawn | Scale | Trained at |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Worker | Thrall | `shadow_thrall` | 40 | 0 | Light | 4 | Melee | 1.5 | melee | all | 4.0 | 14 | 50 / 0 | 1 | 12 | 1 | 1 | Edur Longhall |
| Line | Edur Warrior | `shadow_edur_warrior` | 115 | 2 | Heavy | 11 | Melee | 1.5 | melee | all | 3.4 | 14 | 60 / 20 | 1 | 18 | 1 | 1 | Warrior Lodge |
| Ranged | Shadow Archer | `shadow_archer` | 50 | 0 | Light | 9 | Pierce | 2.0 | 15 | all | 3.4 | 18 | 45 / 50 | 1 | 22 | 1 | 1 | Archer's Shade |
| Shock | Aptorian Stalker | `shadow_aptorian_stalker` | 140 | 1 | Mounted | 12 | Melee | 1.6 | melee | all | 6.4 | 20 | 95 / 30 | 2 | 26 | 1 | 1 | Shadow Kennels |
| Caster | K'risnan Sorcerer | `shadow_krisnan_sorcerer` | 60 | 0 | Light | 9 | Magic | 2.2 | 12 | all | 3.2 | 16 | 100 / 60 | 2 | 30 | 1 | 1 | K'risnan Sanctum |
| Siege | Edur Ram | `shadow_edur_ram` | 220 | 6 | Heavy | 55 | Siege | 3.0 | melee | buildings | 2.6 | 10 | 150 / 120 | 3 | 36 | 1 | 1 | Ram Shed |
| Unique | Hound of Shadow | `shadow_hound` | 220 | 2 | Mounted | 16 | Melee | 1.4 | melee | all | 6.8 | 18 | 150 / 50 | 3 | 32 | 1 | 1 | Shadow Kennels |

**Targets** is `attack.targets` ("buildings" for the Edur Ram, as for the Whirlwind's Battering Ram; "all" for the rest,
which the file leaves out). **Spawn** is `spawnCount` (1 everywhere: no pack item) and **Scale** is `scale` (1 everywhere:
the Shadow are drawn at the template's size). The Hound of Shadow needs Age II (`requires` `["age_ii"]`, as every unique).

### Unit notes

- **Edur Warrior:** ×1.5 vs Mounted (docs/02's Line rule). Slightly lighter and faster than template line infantry.
- **Shadow Archer:** Passive **Shadowed**: becomes Stealthed after 3 s without moving or attacking, anywhere (not just
  forests). The first shot from stealth deals +50% damage, from either stealth (forest or stand-still): the bonus is
  decided when the arrow lands, not when it is loosed, and a shot that misses does not use it up ("Decisions (D-R38)").
  The stand-still stealth has its field since M8-2 (`units.json` `stillStealth`, Schema gaps G1) and the first shot since
  M8-3 (`attack.fromStealthBonus`, G2); both are shipped on the Archer's row (D44). The
  passive check reads "Shadowed" as that field, not as a data passive: a "<Status> after <n> s without moving" sentence
  is compared to the unit's `stillStealth` status and `delay`, both ways (D-H10, BUG-1691).
- **Aptorian Stalker:** ×1.5 vs Light. A demon scout with long sight (20 m). Raids and spots.
- **K'risnan Sorcerer:** splash 1.5 m, detector 10 m. Signature ability **Shadow-step**; gains **Summon Wraiths** with
  Wraith-binding (below).
- **Edur Ram:** attacks buildings only (`attack.targets` `buildings`). Shares the Battering Ram's base model, dressed in
  blackwood and dark sailcloth (saves art time).
- **Hound of Shadow (unique, Age II):** Passive **Pack Hunter**: +10% damage for each other Hound of Shadow within 8 m
  (max +30%): its owner's own Hounds only, at most three counted. **At most 7 Hounds alive** at once, as in the legend.
  The pack bonus has its field since M8-3 (`passives` `nearbyOwn`, Schema gaps G3) and the limit since M8-4 (`units.json`
  `maxAlive`, G4: the Hounds alive plus those queued count, and it stops training only, never a summon); both are
  shipped on the Hound's row (D44). The limit check reads the number in the Hound's description from the
  field (D39, `Content/UnitLimitText`).

### Summoned unit

The Wraith is not one of the seven template slots: Summon Wraiths makes it, nobody trains it. Since M8-6 (docs/03
"Implementation (M8-6)" A; Schema gap G6, built) its `units.json` row says `"slot": "summoned"` and sits beside the seven
template units, outside the one-per-slot rule. Its stats, for that row:

| Unit | Id | HP | Armor | Class | Attack | Type | CD | Range | Targets | Speed | Sight | Lifetime | Summoned by |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Wraith | `shadow_wraith` | 40 | 0 | Light | 8 | Magic | 1.5 | melee | all | 4.5 | 12 | 20 s | Summon Wraiths |

The row as shipped (D44; docs/03 "For the data track (M8-6)"): `id` `shadow_wraith`, `slot` `summoned`, `hp` 40, `armor`
0, `armorClass` `light`, `attack` `{ "value": 8, "type": "magic", "cooldown": 1.5, "range": 0.5, "windup": 0.3 }` (melee is
0.5 m edge to edge; the windup is docs/03's), `speed` 4.5, `sight` 12, `radius` 0.4, and the name and description of "Owner
review" below. It has **no** `trainedAt`, `cost`, `pop`, `trainTime`, `requires` or `maxAlive`: the loader turns each one
down at `units[i].<field>`, whatever its value (`[]` too). The row must be named by a `spawn` effect of a Shadow ability
(Summon Wraiths' is), and it may not appear in an `ai.json` train step or army mix. The 20 s lifetime is not on the unit:
it is the spawn effect's `lifetime` (below).

What the rules give it, as built:

- **Never trained:** a Train order for it is refused at every building (no building trains it), and no building's list
  shows it.
- **Free and brief:** no cost and no population (a summon charges neither), gone after 20 s; it can never be stealthed (a
  summoned unit never is, M4-5). These hold through the summon rules (docs/03 "Implementation (M4-4b-3b)"), keyed on the
  unit being summoned, not on its slot.
- **Worth 0 to the computer player:** it has no cost, so it adds nothing to an army's worth, a defense's answer or an
  intruder count's worth (docs/03 "Implementation (M8-6)" Known limits (1); docs/01 "2026-11-29 (a)" (1)).
- **Left out of the draw rule's "can still train":** a faction's free summoned type does not count as a unit its side can
  still train, so a passive match can still draw.
- **Not in the counter memory:** an enemy Wraith is not counted in the computer player's memory of the enemy's slots (that
  memory stays seven slots wide); it still counts in the enemy army's size and as an intruder.
- **Upgrades:** it has its owner's techs. The Forge's two Armor upgrades (`siege: false`) reach it; the melee and ranged
  weapon upgrades (by attack type `melee` and `pierce`) do not, since it strikes with `magic`.

### Against docs/02's template

Every number of the Units table equals docs/02 "Template baseline stats" for its slot except the ones below; the Thrall
is the template worker exactly, and the Unique (Hound of Shadow) and the Wraith have no template row. The numbers are the
page's since 2026-10-02; the "why" is the data track's reading (D-R38) for the owner to confirm.

| Unit | Stat | Page | Template | Why |
| --- | --- | --- | --- | --- |
| Edur Warrior | HP / Attack / Speed | 115 / 11 / 3.4 | 120 / 10 / 3.2 | Lighter and quicker line: an ambush closes from the forest edge before the enemy forms up |
| Shadow Archer | HP | 50 | 55 | Fragile in the open: its protection is stealth, not hit points |
| Shadow Archer | Attack / Range | 9 / 15 | 8 / 14 | Holds a forest edge and opens the fight from one step beyond the template archer's reach |
| Shadow Archer | Cost / Train | 45 / 50, 22 s | 40 / 45, 20 s | The stand-still stealth and first-shot bonus are paid for in cost and time |
| Aptorian Stalker | HP / CD | 140 / 1.6 | 150 / 1.8 | A raider, not a line breaker: less to kill, faster hits on workers |
| Aptorian Stalker | Speed / Sight | 6.4 / 20 | 6.0 / 16 | The faction's scout: sees and leaves before it is seen |
| Aptorian Stalker | Cost | 95 / 30 | 90 / 30 | Pays 5 gold for the sight and speed |
| K'risnan Sorcerer | Cost | 100 / 60 | 100 / 50 | Shadow-step and Summon Wraiths outweigh a damage spell |
| Edur Ram | Armor / Attack / CD / Range / Speed / Sight / Train | 6 / 55 / 3.0 / melee / 2.6 / 10 / 36 | 4 / 50 / 5.0 / 24 / 2.2 / 18 / 40 | A ram, not an engine: the Whirlwind Battering Ram's pattern (6 / 60 / 3.0 / melee / 2.4 / 10 / 36), a little lighter; no minimum range or splash, buildings only |
| Edur Ram | Cost | 150 / 120 | 200 / 150 | The same pattern: the Battering Ram costs 160 / 120 |

## Abilities

| Ability | Unit | Kind | Range | Radius | Cast | Cooldown | Duration | Effect |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Shadow-step | K'risnan Sorcerer | Target ground | 12 | 4 m | 1.0 s | 40 s | — | Teleport: the caster and own units within 4 m (the gather radius), siege excepted, land at the target point keeping their formation; a blocked spot snaps to free ground within 3 cells. No effect on buildings |
| Summon Wraiths | K'risnan Sorcerer | Summon | — | — | 1.0 s | 50 s | — | Spawn: 3 Wraiths beside the caster for 20 s, own units; needs Wraith-binding. No effect on buildings |

In `abilities.json`, as shipped (D44):

- **Shadow-step:** `kind` `targetGround`, `range` 12, `radius` 4, `castTime` 1.0, `cooldown` 40, `affects` `own_units`,
  `autocast` false, one effect `{ "kind": "teleport", "exceptSlots": ["siege"] }`, exactly docs/03 "For the data track
  (M8-5)", with `"shadow_step"` in the K'risnan Sorcerer's `abilities` list. The `radius` is the gather radius and the
  `range` the farthest cast point; no `duration` is read, and the kept formation and the snap are the rule, not fields. The
  effect loads since M8-5 (Schema gap G5, built) and ships on Shadow-step (D44).
- **Summon Wraiths:** `kind` `summon`, no `range` and no `radius` (a summon whose effects are all `spawn`), `castTime` 1.0,
  `cooldown` 50, no `affects` (`own_units`), `requires` `["shadow_wraith_binding"]`, one effect
  `{ "kind": "spawn", "unit": "shadow_wraith", "count": 3, "lifetime": 20 }` and `autocast` false: exactly docs/03 "For the
  data track (M8-6)" with the faction's own tech id, and `"summon_wraiths"` in the K'risnan Sorcerer's `abilities` list. The
  20 s is the spawn's `lifetime`, so the Duration column is "—". The Wraith's unit row is the "Summoned unit" above (G6,
  built). **The requirement as built** (M8-6 B; G7, built): `requires` is read as a unit's (the faction's or a common tech,
  or an own finished building); it is tested when a cast starts and never after, so a cast under way finishes. While
  Wraith-binding is not researched the order is turned down as any refused cast: nothing spent, no cooldown, and a
  Shift-queued one is not queued. **The computer player's cast as built** (M8-6 C; G8, built): once the requirement is met
  it casts Summon Wraiths at the caster when at least `ai.castMinTargets` enemy units it sees stand within the K'risnan
  Sorcerer's own data `sight` of it (the type's sight, not one a tech raised), on Easy, Normal and Hard alike (every
  difficulty has `useAbilities`).

**Shadow-step as built** (M8-5, and M8-6 for the shots in flight; shipped by D44; docs/03 "Implementation (M8-5)" and
"Implementation (M8-6)" D, docs/01 "2026-11-28 (b)" (2), "2026-11-28 (c)" (1) and "2026-11-28 (f)" (2)). In plain words:

- **Who goes:** the caster always, whatever its slot, and every live unit of the caster's own player whose centre is
  within the 4 m radius of the caster when the cast resolves, except siege (the Edur Ram). Workers and summoned Wraiths go
  too. An ally's units never go, and buildings never move.
- **Where:** the caster lands on the target point (at most 12 m away when the cast starts), every other unit on the target
  point plus its old offset from the caster, so the formation and each unit's facing are kept. When the caster itself
  snaps, the others still aim at the target point plus their offsets, not at where the caster landed (docs/03
  "Implementation (M8-5)" Known limits (2), kept by docs/01 "2026-11-28 (c)" (1) Q2). A unit whose spot is blocked (a
  cliff, a building, a tree or other resource, a closed pocket, the map's border cells, off the map) snaps to the nearest
  free cell within 3 rings of cells (6 m each way),
  on any height level (the step crosses cliffs), never a cell this cast already gave to another snapped unit; with no such
  cell, that unit stays where it is. If the caster itself cannot be placed, nobody moves and the cooldown is still spent.
- **Orders kept:** a marching unit walks on to its goal from the new place, an attacker keeps its target, a gatherer its
  loop and a builder its site; a unit that was casting goes on casting.
- **Stealth:** the caster's own cast counts for its stealth as any cast does. For the carried units the step is a move and
  nothing else: it breaks the stand-still stealth (a Shadow Archer must stand still its 3 s again), and it does not break
  forest stealth, which is neither an attack nor damage (a unit carried from one forest edge to another stays hidden).
- **Alone:** the teleport is the ability's only effect; a second effect beside it is a load error.
- **The computer player** skips a teleport ability (M8-5's guard in `AbilityManager`) until G12's own cast rule exists.
- **Shots in flight miss** (built by M8-6, docs/03 "Implementation (M8-6)" D; docs/01 "2026-11-28 (c)" (1) Q4 and
  "2026-11-28 (f)" (2); BUG-1936). From the tick the step moves a unit (the caster or a carried unit, a snapped one
  included), every aimed shot already flying at it keeps its course, lands at the point it was aimed at and strikes
  nothing, no splash either, as a shot whose target died in flight; it is never steered again, also not when the unit is
  carried back. A unit the step left where it stood (siege, outside the 4 m, another player's, one with no free cell, or
  one set down on its own place) is still hit. A tower's aimed shot follows the same rule; lobs and shots at buildings are
  untouched.

## Buildings

| Slot | Name | Id | HP | Armor | Cost (G/W) | Build (s) | Footprint | Sight | Provides | Requires |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Town Hall | Edur Longhall | `shadow_longhall` | 2400 | 2 | 275 / 275 | 90 | 4×4 | 12 | +10 pop, drop-off, trains Thrall, researches Age II | — |
| House | Hearth-house | `shadow_hearth_house` | 500 | 1 | 0 / 50 | 20 | 2×2 | 12 | +8 pop | — |
| Camp | Thrall Camp | `shadow_thrall_camp` | 600 | 1 | 0 / 75 | 25 | 2×2 | 12 | Drop-off | — |
| Infantry Hall | Warrior Lodge | `shadow_warrior_lodge` | 1200 | 2 | 0 / 150 | 40 | 3×3 | 12 | Trains Edur Warrior | — |
| Ranged Hall | Archer's Shade | `shadow_archers_shade` | 1200 | 2 | 0 / 150 | 40 | 3×3 | 12 | Trains Shadow Archer | — |
| Shock Hall | Shadow Kennels | `shadow_kennels` | 1200 | 2 | 75 / 150 | 45 | 3×3 | 12 | Trains Aptorian Stalker, Hound of Shadow | Warrior Lodge |
| Forge | Blackwood Forge | `shadow_blackwood_forge` | 1000 | 2 | 100 / 100 | 40 | 3×3 | 12 | Upgrades, Wraith-binding | — |
| Caster Hall | K'risnan Sanctum | `shadow_sanctum` | 1200 | 2 | 150 / 150 | 50 | 3×3 | 12 | Trains K'risnan Sorcerer | Age II |
| Siege Works | Ram Shed | `shadow_ram_shed` | 1400 | 2 | 150 / 200 | 55 | 3×3 | 12 | Trains Edur Ram | Age II |
| Watch Tower | Shadow Spire | `shadow_spire` | 800 | 2 | 50 / 125 | 35 | 2×2 | 24 | Attack 10 pierce / 2 s, range 18; sight 24; detector 16 m | Age II |

Building stats are the template's in [02-game-design.md](../02-game-design.md#buildings), unchanged: HP, armor, cost,
build time, footprint, sight and the Watch Tower's attack and detector, in the slot order of the file. No Scale column:
the buildings are drawn at the template's size (`scale` absent, 1).

## Techs

| Id | Name | Researched at | Cost (G/W) | Time (s) | Requires | Effects |
| --- | --- | --- | --- | --- | --- | --- |
| `shadow_wraith_binding` | Wraith-binding | Blackwood Forge | 200 / 150 | 45 | Age II | K'risnan Sorcerer gains Summon Wraiths |

The faction upgrade is the only faction-specific tech, at docs/02's faction-upgrade price (200 G / 150 W, 45 s). Its one
effect, an ability granted to a unit, is not a tech `stat` (those are `attack`, `armor`, `range`, `hp`, `abilityCooldown`
and `statusDuration`); since M8-6 the ability carries it instead: Summon Wraiths' `requires` `["shadow_wraith_binding"]`
(Schema gap G7, built). So the tech's own `effects` list is empty, and since D44 (D43's Q1) `Content/TechContentTests` B and
C read the Effects cell and the faction upgrade line as "<unit> gains <ability>" for every ability whose `requires` names
the tech (the unit the one whose `abilities` list carries it), both ways. The common techs are every faction's: Age II at the Edur Longhall,
and the six shared Forge upgrades at the Blackwood Forge ([02-game-design.md "Forge upgrades"](../02-game-design.md#forge-upgrades)).

## Strengths and weaknesses

- **Strong:** controls forested maps, chooses its fights, punishes armies that march without
  detection, Hounds finish fleeing units, Shadow-step bypasses front lines.
- **Weak:** open maps (Raraku) take away its bonus; detectors (towers, casters, Ravens) hard-counter
  stealth; template-level stats lose straight-up fights.

### Balance risk to watch

Watch Towers and casters arrive in Age II, so before that only the 3 m proximity rule detects
stealth. If forest stealth dominates the early game in playtests, the first fixes to try are, in
order: move the Watch Tower to Age I for all factions, raise the stealth delay from 3 s to 5 s,
or limit forest stealth to units that are standing still.

## AI build order (Normal)

The AI opponent's `game/data/factions/shadow/ai.json` (docs/03 "For the data track (M5-1)" and "Implementation
(M5-8a)") holds one **opening**, read the same way as malazan.md "AI build order (Normal)" (steps run side by side,
one command per step per think, in this order; **Count** is the `train` commands the step queues over its life). Easy,
Normal and Hard all play it, since there is one. The name and description below are what the player may read. The AI
starts with 5 Thralls, 3 on gold and 2 on wood, and keeps 20 workers in Age I and 28 in Age II (the sketch's). The steps,
the mix and the wave are the sketch's and the template rule's; how they play is measured in "First measurement of the
computer player (D44, 2026-11-30)" below "Difficulty".

| # | Id | Name (shown to the player) | Description (shown to the player) |
| --- | --- | --- | --- |
| 1 | `standard` | Forest ambush | Warrior Lodge, Archer's Shade and Shadow Kennels first, then a wave at 18 army pop. |

Not in the file, because the schema has no field for it (Schema gaps G9-G13): the raid at about 5:00 (three Aptorian
Stalkers on the enemy wood line, falling back when an army appears), the Archers' ambush posts in forests on the enemy's
likely path, the expansion's condition and place (the sketch's "next to a forest when army ≥ 14 pop"; the step fires at its
time, near the nearest free gold mine), "prefers to engage near forests", "disengages if losing and re-hides", and
"Shadow-steps onto enemy casters and siege" (the computer player skips a teleport ability: M8-5's guard, until G12's rule
exists). The Blackwood Forge step (22) is not in the sketch: Wraith-binding is researched there, so a step must place it.
Summon Wraiths needs no step: once step 24's Wraith-binding is in, the computer player casts it by the summon rule (gap
G8, built by M8-6; "Abilities" above), on every difficulty.

- **Retreat:** a wave that has lost 50% falls back; a unit under 30% hp counts as wounded (`retreat`; Hard pulls it
  back). The sketch gives none: these are the Malazan page's (the data track's proposal).
- **Later waves:** one wave at a time; a new one starts when none is out, at least `ai.waveCooldown` after the last
  began, at the opening's threshold, and never while the base is defended.
- **High starting resources** (docs/02 "Game flow" 2, docs/03 "Implementation (M6-S6)"): the AI
  plays the same opening as at Standard, but while it holds more gold + wood than the preset's spend-down threshold
  (`rules.json` `startingResources` `high` `aiSpendAbove`) it brings its next timed step forward, trains at every
  producer and leans its gatherers toward the kind it holds less of; Standard has no threshold, so it plays exactly as
  before. Not measured for the Shadow (not pinned): `standard` at High.
- **Defense** (the shared rule in Shadow names; docs/02 "AI opponent", docs/03 "Implementation (M5-4b)" and "(M5-4f)", as
  re-worded in D20, 2026-10-17): a
  threat starts when an own building (a site too) within the defend radius of the Edur Longhall is hit, or an enemy
  soldier (not a worker) is seen within it (`rules.json` `ai.defendRadius` 48 m; the threat holds `ai.defendFor` 20 s
  after the last sign). The AI answers with defenders worth `ai.defendRatio` 1.5 times the intruders' gold + wood cost, at
  least `ai.defendMinValue` 150 (a building hit with nobody seen gets 150), taken from the army at home first (nearest the
  defense point first), then from the members of a wave out (nearest the Edur Longhall first), each only while the
  members left keep the wave's start threshold (`attack.minArmyPop` and `minArmyCost` times the difficulty's wave size ×,
  so a wave sent above it gives its surplus). One Raider (64 gold + wood) is answered with 150 worth, e.g. two Edur Warriors from home (160), and a wave out keeps going.
  A raid worth more than the home army and the wave's spare units together calls the whole wave home (it ends like a
  retreat) and every free army unit answers. A hit that leaves the Edur Longhall below `ai.recallHallHp` 0.5 of its max hp
  does the same, however small the raid. Thralls within `ai.workerFleeRadius` (16 m) of the threat flee to the nearest
  finished drop-off away from the threat (the Edur Longhall or a Thrall Camp, whichever is nearest among those more than
  16 m from the threat; else the nearest one).

#### How the AI adapts

Three rules sit on top of every opening above, the counter shift, the starved charge and the far expansion, and two
notes go with the first: what answers what, and where the shift doesn't show (docs/02 "AI opponent"; docs/03
"Implementation (M5-9a)" and "(M5-9b)"). `Content/AiAdaptsContentTests` pins every number and name in the five
bullets to `ai.json`, `rules.json` and `buildings.json`, both ways (since D44, when the Shadow's files shipped).

- **Counter shift:** the AI remembers how many enemy soldiers of each slot it has seen at once (workers never count, and
  it sees only what its own fog of war shows), and that memory fades to nothing over `rules.json` `ai.counterMemory`
  180 s unless a sighting at least as big renews it. When it picks its next unit, each unit of the opening's army mix
  weighs more by the share of that memory its slot answers, times the difficulty's `counterStrength` in `ai.json`: Easy
  0 (an Easy AI never adapts), Normal 0.5, Hard 1.0. A Shadow AI that has seen only cavalry weighs its Edur Warriors
  ×1.5 on Normal and ×2 on Hard. The shift tilts the army, it doesn't replace it: no unit is weighted below the
  opening's mix, and a unit the mix doesn't list is never added.
- **What answers what** (`rules.json` `ai.counters`, the "Countered by" column of docs/02 "Faction template", in this
  faction's units): enemy Line → K'risnan Sorcerer, Edur Ram; enemy Ranged → Aptorian Stalker; enemy Shock → Edur Warrior;
  enemy Caster → Aptorian Stalker, Shadow Archer; enemy Siege → Edur Warrior, Aptorian Stalker; enemy Unique → none.
- **Starved charge:** when the AI cannot pay for the unit it would train next and no income can close the gap, and it
  has at least `ai.starvedMinArmy` 1 combat unit free, then after `ai.starvedWaveAfter` 60 s in that state it sends
  every free combat unit at you whatever its wave threshold (or hunts, if it knows none of your buildings), again after
  each wave's cooldown, at every difficulty. A raid on its base resets the clock.
- **Far expansion:** when its own gold is spent (short of gold for its next unit, no Thrall on gold and no gold mine it
  knows), it sends a Thrall to look at the start locations nobody took. Once it has seen a free mine (at one of those
  starts or anywhere else) within `ai.farExpandReach` 384 m of its Edur Longhall, with no enemy drop-off by it, it
  builds a Thrall Camp (`shadow_thrall_camp`, 0 gold / 75 wood) beside it and moves gatherers there;
  an Edur Longhall only if it can pay for one. One at a time. The reach holds for every mine, a start location's
  included: a free start farther than that from the hall is not walked to, and a mine beyond it is never taken.
- **Where the shift doesn't show (BUG-1156):** a Warrior Lodge that already takes an Edur Warrior every time its queue
  empties cannot train more of them for the heavier weight, so against cavalry the shift shows only when the bank, not
  the lodge, is the limit (the Malazan pattern; not measured for the Shadow). An enemy Line army seen in Age I shifts
  nothing, since no opening's Age I mix lists a K'risnan Sorcerer or an Edur Ram.

"What answers what" is the shared rule applied to the Shadow units. The data track's proposal for Shadow-only answers is
under "Owner review (D44, shipped)" at the end of this page.

### Opening 1: `standard` (Forest ambush)

The sketch of 2026-10-02 as steps the `ai.json` schema holds: three halls in Age I (the Warrior Lodge and the Archer's
Shade are the two kinds Age II needs; the Shadow Kennels trains the raiders), Age II at 7:00, then a second Edur Longhall,
the K'risnan Sanctum, the Blackwood Forge, the Ram Shed and Wraith-binding. Hearth-houses as the Malazan page builds
them: two early, then one every 7 pop from pop 20, twelve in all.

| # | At | Do | Id | Count | Why |
| --- | --- | --- | --- | --- | --- |
| 1 | time 0 | train | `shadow_thrall` | 15 | Workers to 20 in Age I (5 at the start + 15) |
| 2 | pop 6 | build | `shadow_hearth_house` | 1 | First Hearth-house |
| 3 | pop 8 | build | `shadow_thrall_camp` | 1 | Thrall Camp by the nearest known forest |
| 4 | pop 10 | build | `shadow_warrior_lodge` | 1 | Warrior Lodge |
| 5 | pop 12 | build | `shadow_archers_shade` | 1 | Archer's Shade, Age II's second building kind |
| 6 | pop 13 | build | `shadow_hearth_house` | 1 | Second Hearth-house |
| 7 | pop 15 | build | `shadow_kennels` | 1 | Shadow Kennels (needs the Warrior Lodge): Aptorian Stalkers now, Hounds in Age II |
| 8 | pop 20 | build | `shadow_hearth_house` | 1 | From pop 20 a Hearth-house every 7 pop |
| 9 | pop 27 | build | `shadow_hearth_house` | 1 | |
| 10 | pop 34 | build | `shadow_hearth_house` | 1 | |
| 11 | pop 41 | build | `shadow_hearth_house` | 1 | |
| 12 | pop 48 | build | `shadow_hearth_house` | 1 | |
| 13 | pop 55 | build | `shadow_hearth_house` | 1 | |
| 14 | pop 62 | build | `shadow_hearth_house` | 1 | |
| 15 | pop 69 | build | `shadow_hearth_house` | 1 | |
| 16 | pop 76 | build | `shadow_hearth_house` | 1 | |
| 17 | pop 83 | build | `shadow_hearth_house` | 1 | The 12th Hearth-house: Longhall 10 + 12 × 8 = 106, past the 100 cap |
| 18 | time 420 | research | `age_ii` | 1 | Age II at 7:00 (needs two kinds: the Warrior Lodge and the Archer's Shade; the Kennels is a third) |
| 19 | time 420 | train | `shadow_thrall` | 8 | Workers to 28 in Age II |
| 20 | time 480 | expand | — | 1 | 2nd Edur Longhall near the nearest free gold mine, at Normal's `expandAfter` (480 s); the first Age II step, so it holds the reserve (teblor.md, D32) |
| 21 | time 510 | build | `shadow_sanctum` | 1 | K'risnan Sorcerers, once Age II (60 s) is in |
| 22 | time 540 | build | `shadow_blackwood_forge` | 1 | The Forge, for Wraith-binding (not in the sketch) |
| 23 | time 570 | build | `shadow_ram_shed` | 1 | Edur Rams |
| 24 | time 630 | research | `shadow_wraith_binding` | 1 | The faction upgrade, at the Blackwood Forge (40 s to build) |

**Army composition (`compositions`), weights by pop.** Age I lists only the units the Age I steps can train (the Hound
waits for Age II, the K'risnan Sorcerer and the Edur Ram for their halls), so its weights sum to 65. Hounds at 20% of an
army of 70 pop are about 5 (15 pop), under the limit of 7 (`maxAlive`, G4, built by M8-4). At the limit the computer player
trains the other units of the Age II mix instead (it never waits on the Hound), so the army goes on growing. The first
measurement (D44) never reached the limit: at most 4 Hounds were alive at once in any of its 32 matches.

| Unit | Age I | Age II |
| --- | --- | --- |
| `shadow_edur_warrior` | 25 | 25 |
| `shadow_archer` | 30 | 30 |
| `shadow_aptorian_stalker` | 10 | 10 |
| `shadow_krisnan_sorcerer` | — | 10 |
| `shadow_hound` | — | 20 |
| `shadow_edur_ram` | — | 5 |

- **Composition target (by pop):** 25% Edur Warrior, 30% Shadow Archer, 10% Aptorian Stalker,
  10% K'risnan Sorcerer, 20% Hound of Shadow, 5% Edur Ram.
- **Attack waves:** first at 18 army pop and 1,516 gold + wood (`attack`; the cost of 18 pop of the Age I mix, rounded
  down: Edur Warrior 80 a pop, Shadow Archer 95, Aptorian Stalker 62.5, weighted 25 / 30 / 10). Prefers to engage near
  forests; Shadow-steps onto enemy casters and siege; disengages if losing and re-hides (none of the three is in the file:
  G10, G12, G13).

**Spending on the menu's map (D44, 2026-11-30, gathering gold 0.85 / wood 0.75 a second; `Content/AiSpendingReportTests.GeneratedNormal_Spending_Report`).**
Against an idle seat, 12 forests and 8 mines (the menu's), 20 minutes. Normal, seed 1 (the smallest seed in 1-50 whose Normal pick is this opening): the idle base falls at 488 s; in hand at 5 min 40 gold / 35 wood; the first wave at 372 s; Age II in at 540 s. Easy, seed 1 (Easy always plays the first opening): the idle base falls at 524 s; in hand at 5 min 200 gold / 145 wood; the first wave at 376 s; Age II in at 576 s.

**Houses at the cap (D44, 2026-11-30, measured on the shipped files;
`QA/Content/AiHouseRuleReportTests.MenuMapNormal_HouseSources_Report` and `MenuMapNormal_TwelfthHouse_Report`).**
Since M5-4f the executor skips a house step once the population cap is the hard cap (100): the step is done with no
command sent and no Hearth-house placed. On the menu's map (20 minutes, the other seat idle): Normal, seed 1: the cap reaches 100 at 1008 s; the last Hearth-house step (step 17) is done at a cap of 100; skipped at the hard cap: step 17; 11 Hearth-houses stand at 20:00, 0 past the cap. As on the other
pages, the 12th Hearth-house step measured taken out: without the 12th Hearth-house step (step 17) on the same seed, the cap reaches 100 at 1008 s, and 11 Hearth-houses stand at 20:00, 0 past the cap. The step stays: it is skipped at the hard cap on this seed, and costs nothing there.

## Difficulty

The `difficulties` block of the same `game/data/factions/shadow/ai.json` (docs/02 "AI opponent", docs/03 "For the data
track (M5-1)"): the same rows as every other faction's. Times are in seconds as the file writes them. **Build-order
slack** is how long a step waits after it is due; **wave size ×** scales the attack wave's thresholds above; **gather
bonus** is extra gather rate (docs/02: Hard's 40%); **expands after** is the earliest match time the AI expands. The
`counterStrength` of each row (Easy 0, Normal 0.5, Hard 1) is in "How the AI adapts" above.

| Difficulty | Thinks every (s) | Build-order slack (s) | Wave size × | Gather bonus | Focus fire | Pulls back wounded | Uses abilities | Expands after (s) |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Easy | 2 | 30 | 0.6 | 0% | no | no | yes | 900 |
| Normal | 1 | 5 | 1 | 0% | no | no | yes | 480 |
| Hard | 0.5 | 0 | 1.25 | 40% | yes | yes | yes | 300 |

## First measurement of the computer player (D44, 2026-11-30)

The Shadow shipped (D44), so its `standard` was played for the first time (`Content/ShadowShippedAiReportTests`, a Stress
report: run it by name). Seat 0 is the Shadow computer player, seat 1 the opponent's `standard` (a copy of the data keeps
only that opening in the other factions' files; the Shadow's file has one). Normal against Normal on Vathar Crossing, Pale
Hills and Raraku, seeds 1 and 2, to 15:00; one Easy and one Hard match against each faction (both seats at that
difficulty, Vathar Crossing, seed 1); and three of the Normal matches (seed 1: the Malazan on Vathar Crossing, the
Whirlwind on Pale Hills, the Teblor on Raraku) played on to their end or 72,000 ticks. **Units** are the Shadow seat's alive
at that time (T Thrall, W Edur Warrior, A Shadow Archer, S Aptorian Stalker, K K'risnan Sorcerer, H Hound of Shadow, R Edur
Ram, Wr Wraith); **army** its army pop. **Hounds** is the most alive at once (every tick), and in brackets the most the
limit counted (alive plus queued). **Summon casts** are the resolved casts (Wraiths made). **Short** is the seconds between
3:00 and the last tick with under 100 gold / under 100 wood in the bank; **starved** the seconds in the computer player's
own starved state; **idle** the longest stretch, in ticks, the seat sent no command while it held 100 gold and a worker.
The played-out matches' summon, short, starved and idle columns run to their end.

| Opp. | Map | Seed | Diff. | Age II | 1st wave (army pop) | Waves by 15:00 | Units 10:00 | Army 10:00 | Units 15:00 | Army 15:00 | Hounds | Wraith-binding | Summon casts (Wraiths) | Short (s): gold / wood | Starved (s) | Idle (ticks) | Result |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| malazan | vathar_crossing | 1 | Normal | 13:07 | 6:23 (20) | 3 | T27 W4 A10 S2 K0 H0 R0 Wr0 | 18 | T26 W4 A8 S1 K0 H0 R0 Wr0 | 14 | 0 (0) | never | 0 (0) | 754 / 236 | 0 | 259 | Shadow lost 21:31 |
| malazan | vathar_crossing | 2 | Normal | 13:07 | 6:23 (20) | 3 | T27 W4 A10 S2 K0 H0 R0 Wr0 | 18 | T26 W4 A8 S1 K0 H0 R0 Wr0 | 14 | 0 (0) | never | 0 (0) | 389 / 236 | 0 | 259 | standing at 15:00 |
| malazan | pale_hills | 1 | Normal | 13:59 | 7:07 (18) | 2 | T27 W3 A1 S1 K0 H0 R0 Wr0 | 6 | T26 W6 A9 S2 K0 H0 R0 Wr0 | 19 | 0 (0) | never | 0 (0) | 73 / 609 | 0 | 339 | standing at 15:00 |
| malazan | pale_hills | 2 | Normal | 13:59 | 7:07 (18) | 2 | T27 W3 A1 S1 K0 H0 R0 Wr0 | 6 | T26 W6 A9 S2 K0 H0 R0 Wr0 | 19 | 0 (0) | never | 0 (0) | 73 / 609 | 0 | 339 | standing at 15:00 |
| malazan | raraku | 1 | Normal | never | 6:19 (19) | 1 | T4 W0 A0 S0 K0 H0 R0 Wr0 | 0 | T0 W0 A0 S0 K0 H0 R0 Wr0 | 0 | 0 (0) | never | 0 (0) | 643 / 309 | 0 | 79 | Shadow lost 13:50 |
| malazan | raraku | 2 | Normal | never | 6:19 (19) | 1 | T4 W0 A0 S0 K0 H0 R0 Wr0 | 0 | T0 W0 A0 S0 K0 H0 R0 Wr0 | 0 | 0 (0) | never | 0 (0) | 643 / 309 | 0 | 79 | Shadow lost 13:50 |
| whirlwind | vathar_crossing | 1 | Normal | 8:54 | 6:28 (20) | 2 | T10 W10 A4 S0 K0 H0 R0 Wr0 | 14 | T13 W4 A6 S1 K0 H0 R0 Wr0 | 12 | 0 (1) | never | 0 (0) | 428 / 356 | 0 | 299 | standing at 15:00 |
| whirlwind | vathar_crossing | 2 | Normal | 8:54 | 6:28 (20) | 2 | T10 W10 A4 S0 K0 H0 R0 Wr0 | 14 | T13 W4 A6 S1 K0 H0 R0 Wr0 | 12 | 0 (1) | never | 0 (0) | 428 / 356 | 0 | 299 | standing at 15:00 |
| whirlwind | pale_hills | 1 | Normal | 10:46 | 6:32 (18) | 3 | T28 W8 A8 S2 K0 H0 R0 Wr0 | 20 | T28 W5 A4 S1 K1 H1 R0 Wr0 | 16 | 3 (4) | 13:16 | 14 (42) | 479 / 1322 | 26 | 339 | Shadow lost 32:46 |
| whirlwind | pale_hills | 2 | Normal | 10:46 | 6:32 (18) | 3 | T28 W8 A8 S2 K0 H0 R0 Wr0 | 20 | T28 W5 A4 S1 K1 H1 R0 Wr0 | 16 | 1 (1) | 13:16 | 1 (3) | 227 / 541 | 0 | 299 | standing at 15:00 |
| whirlwind | raraku | 1 | Normal | never | 6:17 (19) | 3 | T28 W4 A4 S3 K0 H0 R0 Wr0 | 14 | T28 W5 A11 S2 K0 H0 R0 Wr0 | 20 | 0 (0) | never | 0 (0) | 562 / 69 | 0 | 169 | standing at 15:00 |
| whirlwind | raraku | 2 | Normal | never | 6:17 (19) | 3 | T28 W4 A4 S3 K0 H0 R0 Wr0 | 14 | T28 W5 A11 S2 K0 H0 R0 Wr0 | 20 | 0 (0) | never | 0 (0) | 562 / 69 | 0 | 169 | standing at 15:00 |
| teblor | vathar_crossing | 1 | Normal | 10:57 | 6:29 (20) | 3 | T28 W7 A8 S3 K0 H0 R0 Wr0 | 21 | T27 W5 A10 S2 K3 H2 R1 Wr0 | 34 | 2 (3) | 13:02 | 0 (0) | 331 / 450 | 0 | 319 | standing at 15:00 |
| teblor | vathar_crossing | 2 | Normal | 10:57 | 6:29 (20) | 3 | T28 W7 A8 S3 K0 H0 R0 Wr0 | 21 | T27 W5 A10 S2 K3 H2 R1 Wr0 | 34 | 2 (3) | 13:02 | 0 (0) | 331 / 450 | 0 | 319 | standing at 15:00 |
| teblor | pale_hills | 1 | Normal | 11:37 | 6:36 (18) | 3 | T28 W10 A6 S2 K0 H0 R0 Wr0 | 20 | T28 W5 A9 S2 K1 H1 R1 Wr0 | 26 | 1 (1) | 12:56 | 0 (0) | 79 / 625 | 0 | 359 | standing at 15:00 |
| teblor | pale_hills | 2 | Normal | 11:37 | 6:36 (18) | 3 | T28 W10 A6 S2 K0 H0 R0 Wr0 | 20 | T28 W5 A9 S2 K1 H1 R1 Wr0 | 26 | 1 (1) | 12:56 | 0 (0) | 79 / 625 | 0 | 359 | standing at 15:00 |
| teblor | raraku | 1 | Normal | 11:41 | 6:19 (19) | 3 | T28 W3 A11 S2 K0 H0 R0 Wr0 | 18 | T28 W7 A15 S2 K1 H2 R0 Wr0 | 34 | 4 (4) | 13:15 | 0 (0) | 456 / 584 | 0 | 579 | Shadow won 18:36 |
| teblor | raraku | 2 | Normal | 11:41 | 6:19 (19) | 3 | T28 W3 A11 S2 K0 H0 R0 Wr0 | 18 | T28 W7 A15 S2 K1 H2 R0 Wr0 | 34 | 2 (2) | 13:15 | 0 (0) | 456 / 368 | 0 | 359 | standing at 15:00 |
| shadow | vathar_crossing | 1 | Normal | 9:04 | 6:20 (20) | 3 | T23 W11 A2 S2 K0 H0 R0 Wr0 | 17 | T27 W5 A8 S1 K3 H1 R1 Wr0 | 27 | 1 (2) | 11:57 | 1 (3) | 391 / 298 | 0 | 278 | standing at 15:00 |
| shadow | vathar_crossing | 2 | Normal | 9:04 | 6:20 (20) | 3 | T23 W11 A2 S2 K0 H0 R0 Wr0 | 17 | T27 W5 A8 S1 K3 H1 R1 Wr0 | 27 | 1 (2) | 11:57 | 1 (3) | 391 / 298 | 0 | 278 | standing at 15:00 |
| shadow | pale_hills | 1 | Normal | 11:52 | 6:48 (18) | 3 | T27 W9 A3 S4 K0 H0 R0 Wr0 | 20 | T25 W4 A6 S1 K1 H1 R0 Wr0 | 17 | 1 (1) | 13:14 | 1 (3) | 125 / 624 | 0 | 359 | standing at 15:00 |
| shadow | pale_hills | 2 | Normal | 11:52 | 6:48 (18) | 3 | T27 W9 A3 S4 K0 H0 R0 Wr0 | 20 | T25 W4 A6 S1 K1 H1 R0 Wr0 | 17 | 1 (1) | 13:14 | 1 (3) | 125 / 624 | 0 | 359 | standing at 15:00 |
| shadow | raraku | 1 | Normal | 12:09 | 6:19 (19) | 4 | T28 W2 A10 S2 K0 H0 R0 Wr0 | 16 | T12 W2 A12 S1 K0 H0 R0 Wr0 | 16 | 1 (1) | never | 0 (0) | 606 / 206 | 0 | 219 | standing at 15:00 |
| shadow | raraku | 2 | Normal | 12:09 | 6:19 (19) | 4 | T28 W2 A10 S2 K0 H0 R0 Wr0 | 16 | T12 W2 A12 S1 K0 H0 R0 Wr0 | 16 | 1 (1) | never | 0 (0) | 606 / 206 | 0 | 219 | standing at 15:00 |
| malazan | vathar_crossing | 1 | Easy | 10:07 | 6:00 (11) | 5 | T26 W5 A5 S1 K0 H0 R0 Wr0 | 12 | T24 W0 A2 S1 K1 H1 R1 Wr0 | 12 | 2 (2) | 13:33 | 1 (3) | 378 / 332 | 0 | 319 | standing at 15:00 |
| whirlwind | vathar_crossing | 1 | Easy | 9:28 | 6:10 (11) | 4 | T22 W7 A4 S0 K0 H0 R0 Wr0 | 11 | T28 W5 A5 S1 K2 H0 R1 Wr0 | 19 | 2 (2) | 12:01 | 2 (6) | 386 / 351 | 0 | 359 | standing at 15:00 |
| teblor | vathar_crossing | 1 | Easy | 9:18 | 5:56 (11) | 3 | T22 W7 A5 S0 K0 H0 R0 Wr0 | 12 | T20 W1 A2 S0 K1 H0 R0 Wr0 | 5 | 1 (1) | 13:11 | 1 (3) | 335 / 364 | 0 | 359 | standing at 15:00 |
| shadow | vathar_crossing | 1 | Easy | 10:12 | 6:00 (12) | 3 | T27 W6 A8 S2 K0 H0 R0 Wr0 | 18 | T27 W5 A6 S1 K2 H1 R1 Wr0 | 23 | 2 (2) | 11:57 | 0 (0) | 408 / 305 | 0 | 399 | standing at 15:00 |
| malazan | vathar_crossing | 1 | Hard | 8:22 | 6:11 (24) | 2 | T28 W10 A7 S4 K0 H1 R0 Wr0 | 28 | T0 W0 A0 S0 K0 H0 R0 Wr0 | 0 | 2 (2) | never | 0 (0) | 390 / 129 | 0 | 219 | standing at 15:00 |
| whirlwind | vathar_crossing | 1 | Hard | 8:22 | 6:08 (25) | 2 | T26 W12 A5 S0 K0 H0 R0 Wr0 | 17 | T8 W5 A0 S1 K1 H1 R1 Wr0 | 15 | 1 (1) | 12:09 | 0 (0) | 416 / 110 | 0 | 209 | standing at 15:00 |
| teblor | vathar_crossing | 1 | Hard | 8:21 | 6:10 (26) | 3 | T28 W7 A8 S3 K0 H0 R0 Wr0 | 21 | T26 W11 A15 S3 K5 H3 R2 Wr0 | 57 | 3 (4) | 11:26 | 4 (12) | 251 / 327 | 0 | 189 | standing at 15:00 |
| shadow | vathar_crossing | 1 | Hard | 11:10 | 6:11 (24) | 2 | T28 W11 A12 S5 K0 H0 R0 Wr0 | 33 | T0 W6 A7 S1 K1 H1 R0 Wr0 | 20 | 1 (1) | never | 0 (0) | 362 / 320 | 0 | 229 | standing at 15:00 |

What it shows, on Normal (24 matches):

- **Seeds 1 and 2 play the same match** on each named map (every seat has one opening, so the seed picks nothing): the
  table's pairs agree to 15:00, and only the played-out seed-1 rows run on.
- **The wave at 18 army pop holds:** the first wave leaves at 6:17-7:07 with 18-20 army pop in every match.
- **Age II is late:** the plan researches it at 7:00; the seat finished it at 8:54-13:59, and never on Raraku against the
  Malazan or the Whirlwind (4 of 24). Gold is the bank that runs short (under 100 gold for 73-643 of the 720 seconds from 3:00
  to 15:00). Filed for the balance pass (BUG-2020); the plan stays the page's.
- **The Age II army:** a K'risnan Sorcerer or a Hound alive at 15:00 in 12 of 24 (never against the Malazan); Wraith-binding
  researched by 15:00 in 12 of 24 (11:57-13:16); Summon Wraiths cast by 15:00 in 6 of 24 (once each).
- **Hounds never over 7:** at most 4 alive at once in any match (the limit never reached).
- **The three played-out matches:** the Shadow lost to the Malazan on Vathar Crossing at 21:31 and to the Whirlwind on Pale
  Hills at 32:46, and beat the Teblor on Raraku at 18:36.
- **Criterion 9:** no exception and no invariant failure in any of the 32 matches; every one stands or properly ended at its
  last tick; no Shadow seat sat still (the longest stretch without a command while holding 100 gold and a worker was 579
  ticks).

Easy (4) reached Age II at 9:18-10:12 and waved at 5:56-6:10 with 11-12 army pop (18 × 0.6); Hard (4) at 8:21-11:10, waving
at 6:08-6:11 with 24-26 army pop. On Hard against the Malazan the seat had no unit left at 15:00 but still stood (its
buildings); against the Shadow it had lost every Thrall.

**The data hash moved once (D44):** 4A5DDEA4C39B9623 -> 10627DEC81E3A374 (the golden replay's header, `cross_map_seed1.replay`, regenerated;
its `k` lines are unchanged, since it plays no Shadow unit). Older saves and recordings stop loading (`DataMismatch`).

## Art notes

- **Palette:** ash grey skin, slate, dusk violet, dark teal accents, blackwood. Team color on
  cloaks and banners. Stealthed units render as a dark, semi-transparent shimmer for their owner.
- **Silhouettes:** Edur are tall and slender with long dark hair. Aptorians are spindly,
  long-limbed, insect-like demons. Hounds of Shadow are horse-sized dogs with glowing eyes.
  Wraiths are translucent skeletal figures.
- **Likely sources:** KayKit Adventurers recolored grey for the Edur; KayKit Skeletons with a
  ghost shader for Wraiths; Hounds as a Quaternius wolf scaled 1.6× with a dark material if
  it reads well, otherwise AI-generated; Aptorian AI-generated. Details in
  [04-art-pipeline.md](../04-art-pipeline.md).

## Codename → release name

| Internal codename | Proposed release name |
| --- | --- |
| Shadow / Tiste Edur | The Shade Kin |
| Edur Warrior | Shade Warrior |
| Edur Longhall / Edur Ram | Shade Longhall / Shade Ram |
| K'risnan Sorcerer / K'risnan Sanctum | Shade Priest / Shade Sanctum |
| Aptorian Stalker | Shade Stalker |
| Hound of Shadow | Shade Hound |
| Emurlahn (warren) | (drop) |
| Thrall, Shadow Archer, Wraith, Shadow-step, Wraith-binding, other buildings | Keep (generic) |

## Schema gaps (D-R38)

What each mechanic on this page needs from the loader on `main` (2026-11-14; G1 re-read 2026-11-18 by D34: built by
M8-2; G2 and G3 re-read 2026-11-24 by D35: built by M8-3; G4 re-read 2026-11-26 by D39: built by M8-4; G5 re-read 2026-11-28 by D41: built by M8-5; G6, G7 and G8 re-read 2026-11-29 by D43: built by M8-6; G1-G8 shipped 2026-11-30 by D44, G9-G14 still open). Every mechanic of the faction bonus, the unit notes, the summoned unit, the abilities, the techs and the AI
sketch is listed once: either the field that holds it today,
or a gap row below with the field the data track would want (a proposal; the sim track names the real one).

| Mechanic | Where on the page | Today |
| --- | --- | --- |
| Forest stealth: non-siege units in or beside a forest, 3 s without attacking or losing hp | Faction bonus | `faction.json` `forestStealth` `{ status, delay, exceptSlots }` (M8-1) |
| Detection by detectors and enemies within 3 m | Faction bonus | `rules.json` `stealth.proximity`; units' and buildings' `detector` (M4-5) |
| ×1.5 vs Mounted (Edur Warrior), ×1.5 vs Light (Aptorian Stalker) | Unit notes | `units.json` `attack.bonusVs` |
| Long sight 20 m (Aptorian Stalker) | Unit notes | `units.json` `sight` |
| Splash 1.5 m, detector 10 m (K'risnan Sorcerer) | Unit notes | `attack.splash`, `detector` |
| Attacks buildings only (Edur Ram) | Unit notes | `attack.targets` `buildings` (M4-2a) |
| Hound needs Age II, trained at the Shadow Kennels | Units | `requires` `["age_ii"]`, `trainedAt` `shadow_kennels` |
| Stand-still stealth anywhere (Shadow Archer) | Unit notes | `units.json` `stillStealth` `{ status, delay }` (M8-2; gap G1, built) |
| First shot from stealth +50% (Shadow Archer) | Unit notes | `units.json` `attack.fromStealthBonus` (M8-3; gap G2, built) |
| Pack Hunter: +10% per other Hound within 8 m, max +30% | Unit notes | `units.json` `passives` `{ trigger: nearbyOwn, units, radius, damageBonus, maxStacks }` (M8-3; gap G3, built) |
| At most 7 Hounds alive | Unit notes | `units.json` `maxAlive` (M8-4; gap G4, built) |
| Shadow-step: group teleport, siege excepted, formation kept, snap to free cells | Abilities | `abilities.json` effect `teleport` `{ kind, exceptSlots }` on a `targetGround` ability with `affects` `own_units` (M8-5; gap G5, built) |
| Summon Wraiths: 3 units beside the caster for 20 s, 1.0 s cast, 50 s cooldown | Abilities | `kind` `summon`, effect `spawn` `{ unit, count, lifetime }` (M4-4b-3b) |
| Wraith: a unit row outside the seven slots, never trained | Summoned unit | `units.json` `"slot": "summoned"`, no training fields (M8-6; gap G6, built) |
| Wraith: no cost, no pop | Summoned unit | the summon rule (a summoned unit is charged nothing) |
| Wraith can't be stealthed | Summoned unit | the stealth rule (`IsSummoned`, M4-5 / M8-1) |
| Wraith-binding grants Summon Wraiths | Faction upgrade, Techs | `abilities.json` `requires` `["shadow_wraith_binding"]` on Summon Wraiths (M8-6; gap G7, built) |
| The AI casts Summon Wraiths | AI build order | the summon cast rule: `rules.json` `ai.castMinTargets` seen enemies within the caster type's `sight` (M8-6; gap G8, built) |
| The AI's raid, ambush posts, expansion condition and place, forest fights, disengage, Shadow-step targets | AI build order | gaps G9-G13 |
| A Shadow-only counter answer (Hounds against Ranged and Casters) | Owner review | gap G14 |
| Workers, houses, halls, Age II, the expansion at 8:00, the army mix, the wave | AI build order | `ai.json` `buildOrder` (`train` / `build` / `research` / `expand`), `compositions`, `attack` |

| Gap | Mechanic | Why no field holds it | Field wanted (proposal) |
| --- | --- | --- | --- |
| G1 | Shadow Archer: Stealthed after 3 s without moving or attacking, anywhere | **Built (M8-2, 2026-11-17):** the field is on `main` (docs/03 "Implementation (M8-2)"); shipped by D44 (2026-11-30) in the Shadow's files. Before M8-2, `forestStealth` was faction-wide and needed a tree, and no unit field gave a stealth | `units.json` `stillStealth { "status": "stealthed", "delay": 3 }` (docs/03 "For the data track (M8-2)"): held while the unit has not moved, attacked or cast, or lost hp for `delay`; the Archer's row carries it (D44) |
| G2 | Shadow Archer: the first shot from stealth deals +50% | **Built (M8-3, 2026-11-20):** the field is on `main` (docs/03 "Implementation (M8-3)"); shipped by D44 (2026-11-30) in the Shadow's files. Before M8-3 no attack field read the attacker's stealth (`damageBonus` was a status's, frenzied kind) | `units.json` `shadow_archer` `"attack": { "fromStealthBonus": 0.5 }`, beside its other attack fields (docs/03 "For the data track (M8-3)"): a hit whose attacker is Stealthed, and not Revealed, when its damage is worked out (an arrow when it lands) deals ×1.5, from any stealth; the Archer's row carries it (D44) |
| G3 | Pack Hunter: +10% damage per other Hound within 8 m, max +30% | **Built (M8-3, 2026-11-20):** the trigger is on `main` (docs/03 "Implementation (M8-3)"); shipped by D44 (2026-11-30) in the Shadow's files. Before M8-3 the passive triggers were `whenBelowHp`, `onDeath`, `onHit`, and nothing counted nearby friends | `units.json` `shadow_hound` `"passives": [{ "trigger": "nearbyOwn", "units": ["shadow_hound"], "radius": 8, "damageBonus": 0.1, "maxStacks": 3 }]` (docs/03 "For the data track (M8-3)"; the page proposed `nearbyAllies`): the owner's other live Hounds whose centre is within 8 m, counted when the hit's damage is worked out, at most 3; the Hound's row carries it (D44) |
| G4 | At most 7 Hounds alive at once | **Built (M8-4, 2026-11-26):** the field is on `main` (docs/03 "Implementation (M8-4)"); shipped by D44 (2026-11-30) in the Shadow's files. Before M8-4 there was no per-type limit, and only the population cap limited training | `units.json` `shadow_hound` `"maxAlive": 7`, beside its other fields (docs/03 "For the data track (M8-4)"): the player's live Hounds, however made (a summon included), plus those its queued items will spawn (a pack item counts its whole pack; the Hound's `spawnCount` is 1); a Train that would pass 7 is refused, nothing paid (the button reads "Limit reached"). Training only: a summon is never refused. The computer player trains the other units of its mix at the limit, and a `train` step of Hounds counts as done there. The Hound's row carries it (D44) |
| G5 | Shadow-step: the caster and own non-siege units within 4 m move to the point, keeping their formation; blocked cells snap to the nearest free one | **Built (M8-5, 2026-11-28):** the effect is on `main` (docs/03 "Implementation (M8-5)"); shipped by D44 (2026-11-30) in the Shadow's files. Before M8-5 `teleport` was a planned effect kind the loader turned away, and no effect field named the slots a group ability leaves behind | effect `{ "kind": "teleport", "exceptSlots": ["siege"] }` on a `targetGround` ability with `affects` `own_units` (docs/03 "For the data track (M8-5)"): its `radius` the gather radius (4), its `range` the farthest cast point (12); the caster goes whatever its slot, own units only, and the kept formation and the snap (3 rings of cells) are the rule, not fields; the K'risnan Sorcerer's Shadow-step carries it (D44) |
| G6 | The Wraith as a unit type with no slot, no producer, no cost or train time | **Built (M8-6, 2026-11-29):** the field is on `main` (docs/03 "Implementation (M8-6)"); shipped by D44 (2026-11-30) in the Shadow's files. Before M8-6 `units.json` took exactly one unit per template slot and every unit needed `trainedAt`, `cost`, `pop` and `trainTime` | `"slot": "summoned"` (docs/03 "For the data track (M8-6)"): any number of such rows beside the seven template units; `trainedAt`, `cost`, `pop`, `trainTime`, `requires` and `maxAlive` are each a load error on it; a `spawn` effect of its own faction must name it, and no `ai.json` train step or army mix may; the Wraith's row carries it (D44) |
| G7 | Wraith-binding: K'risnan Sorcerers gain Summon Wraiths | **Built (M8-6, 2026-11-29):** the field is on `main` (docs/03 "Implementation (M8-6)"); shipped by D44 (2026-11-30) in the Shadow's files. Before M8-6 an ability had no `requires`, and no tech `stat` (`attack`, `armor`, `range`, `hp`, `abilityCooldown`, `statusDuration`) grants an ability | `abilities.json` `requires` `["shadow_wraith_binding"]` (docs/03 "For the data track (M8-6)"): read as a unit's `requires` (techs, own finished buildings), tested when a cast starts and never after; until met the order is turned down with nothing spent and the computer player leaves the ability alone; Summon Wraiths carries it (D44) |
| G8 | The AI casts Summon Wraiths | **Built (M8-6, 2026-11-29):** the rule is on `main` (docs/03 "Implementation (M8-6)"); shipped by D44 (2026-11-30) in the Shadow's files. Before M8-6 the computer player sent a summon only when `ai.castMinTargets` enemies stood within its `radius`, and a spawn-only summon has no `radius`, so no seat ever sent one | no new field (docs/03 "For the data track (M8-6)"): the computer player casts a spawn-only summon at the caster when `ai.castMinTargets` enemies it sees stand within the caster type's data `sight`, once the ability's `requires` is met, on Easy, Normal and Hard |
| G9 | Raid at ~5:00: 3 Aptorian Stalkers hit the enemy wood line and fall back when an army appears | An opening has one wave threshold and target rule; no raid party | an opening `raids: [{ "at": { "time": 300 }, "unit": "shadow_aptorian_stalker", "count": 3, "target": "wood" }]` |
| G10 | Archers wait in forests on the enemy's likely path; the army prefers to engage near forests | The AI rallies at a point by the hall and attacks the nearest known building | a `rules.json` / opening rally preference `rallyNear: "forest"` |
| G11 | 2nd Edur Longhall next to a forest when army ≥ 14 pop | An `expand` step fires at its trigger (time, pop or workers) near the nearest free gold mine | a step condition `armyPop`, and an expansion site preference `near: "forest"` |
| G12 | Shadow-steps onto enemy casters and siege | The computer player skips a teleport ability (M8-5's guard in `AbilityManager`) until this rule exists; its ground rule aims at clumps of enemies | a teleport cast rule: the nearest seen enemy caster or siege within `range`, with own units to carry |
| G13 | Disengages if losing and re-hides | The retreat goes home at a loss share; it doesn't look for a forest | `retreat.to: "forest"` (fall back to the nearest forest cell instead of the hall) |
| G14 | Hounds answer enemy Ranged and Casters | `rules.json` `ai.counters` is one rule by slot for every faction and gives the Unique slot nothing (the Teblor's same request, D-R36) | a per-faction `ai.json` `counters` override (the faction's own answer list for an enemy slot). A `unique` answer in the shared `rules.json` `ai.counters` loads today (an answer list takes any slot id), but it is not enough: the shared rule would send every faction's unique (the Sapper, the War-dog, the Zealot) against enemy Ranged and Casters too |

## Owner review (D44, shipped)

The words the Shadow files carry since D44, for the owner to read (codenames, as the other factions' files; the release names
are the table above, and none of them appears here). Each description is one or two short sentences of at most 144
characters, names only Shadow things, and says "needs X" exactly for a building's requirements (the content pins' rules
for every faction). D-R38 proposed them; D44 shipped them to the letter, with one change: the opening's description, re-read
against the first measurement (below the table). The Archer's, the Hound's, the Wraith's and the two abilities' numbers are
the page's, on the schemas G1-G8 (M8-2 to M8-6). Since D35 the content checks read the two bonuses in a
unit's description: a unit with `attack.fromStealthBonus` must state it ("50% more damage" in its first-shot sentence), one
with a `nearbyOwn` passive its per-Hound percent, its cap and its reach (`Content/UnitHitBonusText`); the Archer's and the
Hound's sentences below pass it. Since D-H10 (BUG-1690) that check reads a percentage as a hit bonus only when the unit
has the field or the sentence has first-shot or pack words ("other ... within", "each other"), so a sentence stating a
slow or a frenzy ("each bite slows by 20%") is left to the passive and status pins. Since D39 the content checks read the
limit too: a unit with `maxAlive` must state it after "at most" or "no more than" in a sentence about living at once ("No
more than 7 can live at once"), and a sentence stating a limit needs the field, with the field's number
(`Content/UnitLimitText`); the Hound's sentence below passes it. Since D-H11 (BUG-1880) the number must count the unit
itself, in one of three ways: the number alone, said to be alive ("never more than 7 alive", "no more than 7 can live");
"of them" or the unit's own name, with an alive word or "at once" ("at most 7 Hounds at once" also reads); or another
noun as the subject of the verb "live" ("no more than 7 Hounds live at once"). Any other count is of targets or
projectiles and is not read as a limit ("strikes up to 3 foes at once"; since D40, BUG-1920, also "bites up to 3 foes
living nearby" and "up to 3 are hit at once while it is alive"). The same narrowing means two wordings with another noun
no longer read as a limit (BUG-1964 item 3): "No more than 7 Hounds are alive at once." and "At most 7 Hounds living at
once." ("are alive" or "living" after another noun reads as a count of targets, as "2 enemies remain alive" does). On a
unit without `maxAlive` either would pass the limit check unread; on the Hound both still read, since "Hounds" is its own
name. A description that means a limit uses one of the three ways above. Since D-H11 the readiness check
(`Content/PagePinReadinessTests`) holds the G4 row to the Hound's note and this sentence too. Since D41
`Content/ShadowStepPagePinTests` loads Shadow-step's fields from the "Abilities" bullet, with the name and description
below, and holds them, its Abilities row and its description to the shipped ability (D44; before, to a copy). Since D43
`Content/ShadowSummonPagePinTests` reads the Wraith's row from "Summoned unit" and Summon Wraiths from its "Abilities"
bullet, with the names and descriptions below, and since D44 holds every number of both rows to the shipped files and to
docs/03 (D43 held them to a copy with a fourth, Shadow-shaped faction, `Content/ShadowRosterCopy`).
Since D-H12 (BUG-1968) it also holds every place that writes those numbers again: each field of "The row as shipped" (D-H12's
"The row as it will be written") (and its "melee is 0.5 m" and "20 s lifetime") to the table row, the Targets cell to docs/03, and "gone after
20 s", the bullet's spawn lifetime, Summon Wraiths' Schema gaps row and the two descriptions below (a count before
"Wraiths", seconds before "seconds", no other number) to the loaded definitions.

| File | Id | Name (`displayName`) | Description (`description`) |
| --- | --- | --- | --- |
| `faction.json` | `shadow` | Shadow | Grey-skinned sea clans and the Hounds of their dusk realm. They hide in forests, strike from stealth and run down whoever flees. |
| `faction.json` bonus | — | Children of Shadow | Units other than siege that stand in or beside a forest and have not attacked or lost hit points for 3 seconds become Stealthed. |
| `units.json` | `shadow_thrall` | Thrall | Gathers gold and wood, raises buildings, and repairs them. Stays hidden at a forest edge while it chops. |
| `units.json` | `shadow_edur_warrior` | Edur Warrior | A tall, grey-skinned spearman, lighter and quicker than most line infantry, who holds the front and cuts down cavalry. |
| `units.json` | `shadow_archer` | Shadow Archer | Vanishes once it has stood still for 3 seconds, forest or not. Its first shot from hiding deals 50% more damage. |
| `units.json` | `shadow_aptorian_stalker` | Aptorian Stalker | A long-limbed demon that sees far, raids worker lines and runs down archers and casters. |
| `units.json` | `shadow_krisnan_sorcerer` | K'risnan Sorcerer | Shadow-steps nearby soldiers across the field in an instant and blasts clumped foes with dusk magic. Detects hidden units. |
| `units.json` | `shadow_edur_ram` | Edur Ram | A blackwood ram that smashes buildings and cannot strike soldiers. Easy prey for melee troops. |
| `units.json` | `shadow_hound` | Hound of Shadow | A horse-sized hound: each other Hound within 8 m adds 10% damage, up to 30%. No more than 7 can live at once. |
| `units.json` | `shadow_wraith` | Wraith | A spirit bound to fight for 20 seconds. It costs nothing, takes no population, and can never hide. |
| `buildings.json` | `shadow_longhall` | Edur Longhall | The heart of an Edur village. Thralls bring gold and wood here, and it trains new Thralls. |
| `buildings.json` | `shadow_hearth_house` | Hearth-house | A clan hearth under a turf roof for another family, raising your population cap by 8. |
| `buildings.json` | `shadow_thrall_camp` | Thrall Camp | A forward store where Thralls drop off gold and wood, so they spend less time walking. |
| `buildings.json` | `shadow_warrior_lodge` | Warrior Lodge | Trains the Edur Warrior, the spearman who holds the line and stops cavalry. |
| `buildings.json` | `shadow_archers_shade` | Archer's Shade | Trains the Shadow Archer, who disappears wherever it stands still. |
| `buildings.json` | `shadow_kennels` | Shadow Kennels | Trains the Aptorian Stalker and the Hound of Shadow; needs a Warrior Lodge. |
| `buildings.json` | `shadow_blackwood_forge` | Blackwood Forge | Forges blackwood weapons and armor for the clans, and Wraith-binding once you reach Age II. |
| `buildings.json` | `shadow_sanctum` | K'risnan Sanctum | Trains the K'risnan Sorcerer, who steps soldiers through shadow and binds Wraiths; needs Age II. |
| `buildings.json` | `shadow_ram_shed` | Ram Shed | Trains the Edur Ram, which batters down buildings; needs Age II. |
| `buildings.json` | `shadow_spire` | Shadow Spire | A dark spire that watches the forest edge, spots hidden enemies and shoots at intruders; needs Age II. |
| `techs.json` | `shadow_wraith_binding` | Wraith-binding | Binds the restless dead to the K'risnan: Sorcerers gain Summon Wraiths. Needs Age II. |
| `abilities.json` | `shadow_step` | Shadow-step | Moves the caster and own soldiers within 4 m to a point up to 12 m away in an instant, keeping their formation. Siege stays behind. |
| `abilities.json` | `summon_wraiths` | Summon Wraiths | Summons 3 Wraiths beside the caster. They fight for 20 seconds, then fade. |
| `ai.json` opening | `standard` | Forest ambush | Warrior Lodge, Archer's Shade and Shadow Kennels first, then a wave at 18 army pop. |

The opening's description promises only what its steps and mix make sure of (BUG-1390's lesson). D-R38 proposed "...; a
wave at 18 army pop, then Age II brings K'risnan Sorcerers and Hounds."; the first measurement (D44) shows the first half on
Normal in every match (a wave at 6:17-7:07 of 18-20 army pop) but not the second: on Normal the seat reached Age II at 8:54-13:59
or never (4 of 24 matches), and had a K'risnan Sorcerer or a Hound alive at 15:00 in 12 of 24, never against the Malazan.
So the shipped description stops at the wave, the plan stays the page's, and the late Age II is filed for the balance pass
(BUG-2020).

**The shipped numbers (D44).** Every Shadow entry as `game/data/factions/shadow/` writes it (seconds as the files write
them; the content pins hold each to the tables above). Units (the seven template rows and the summoned Wraith):

| Id | HP | Armor | Class | Attack | Type | CD | Range | Windup | Targets | Speed | Sight | Radius | Cost (G/W) | Pop | Train | Other fields |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `shadow_thrall` | 40 | 0 | light | 4 | melee | 1.5 | 0.5 | 0.3 | all | 4.0 | 14 | 0.4 | 50 / 0 | 1 | 12 | trained at `shadow_longhall`; tags worker, biological |
| `shadow_edur_warrior` | 115 | 2 | heavy | 11 | melee | 1.5 | 0.5 | 0.3 | all | 3.4 | 14 | 0.4 | 60 / 20 | 1 | 18 | `bonusVs` mounted 1.5; at `shadow_warrior_lodge`; tags infantry, biological |
| `shadow_archer` | 50 | 0 | light | 9 | pierce | 2.0 | 15 | 0.4 | all | 3.4 | 18 | 0.4 | 45 / 50 | 1 | 22 | projectile `arrow`; `fromStealthBonus` 0.5; `stillStealth` stealthed, 3; at `shadow_archers_shade`; tags infantry, biological |
| `shadow_aptorian_stalker` | 140 | 1 | mounted | 12 | melee | 1.6 | 0.5 | 0.3 | all | 6.4 | 20 | 0.7 | 95 / 30 | 2 | 26 | `bonusVs` light 1.5; at `shadow_kennels`; tags cavalry, biological |
| `shadow_krisnan_sorcerer` | 60 | 0 | light | 9 | magic | 2.2 | 12 | 0.4 | all | 3.2 | 16 | 0.4 | 100 / 60 | 2 | 30 | splash 1.5; detector 10; projectile `magic_bolt`; abilities `shadow_step`, `summon_wraiths`; at `shadow_sanctum`; tags caster, biological |
| `shadow_edur_ram` | 220 | 6 | heavy | 55 | siege | 3.0 | 0.5 | 0.3 | buildings | 2.6 | 10 | 0.9 | 150 / 120 | 3 | 36 | at `shadow_ram_shed`; tags siege, mechanical |
| `shadow_hound` | 220 | 2 | mounted | 16 | melee | 1.4 | 0.5 | 0.3 | all | 6.8 | 18 | 0.7 | 150 / 50 | 3 | 32 | requires `age_ii`; `nearbyOwn` `shadow_hound`, 8 m, 0.1, at most 3; `maxAlive` 7; at `shadow_kennels`; tags biological |
| `shadow_wraith` | 40 | 0 | light | 8 | magic | 1.5 | 0.5 | 0.3 | all | 4.5 | 12 | 0.4 | — | — | — | slot `summoned`; tags infantry |

Every unit's `model` is `shadow/<id>` (no model file exists yet, so each is drawn as a capsule), and none sets `scale` or
`spawnCount` (1). Buildings (the template's, as "Buildings" says):

| Id | HP | Armor | Cost (G/W) | Build (s) | Footprint | Pop | Drop-off | Requires | Other fields |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `shadow_longhall` | 2400 | 2 | 275 / 275 | 90 | 4×4 | 10 | yes | — | — |
| `shadow_hearth_house` | 500 | 1 | 0 / 50 | 20 | 2×2 | 8 | no | — | — |
| `shadow_thrall_camp` | 600 | 1 | 0 / 75 | 25 | 2×2 | 0 | yes | — | — |
| `shadow_warrior_lodge` | 1200 | 2 | 0 / 150 | 40 | 3×3 | 0 | no | — | — |
| `shadow_archers_shade` | 1200 | 2 | 0 / 150 | 40 | 3×3 | 0 | no | — | — |
| `shadow_kennels` | 1200 | 2 | 75 / 150 | 45 | 3×3 | 0 | no | `shadow_warrior_lodge` | — |
| `shadow_blackwood_forge` | 1000 | 2 | 100 / 100 | 40 | 3×3 | 0 | no | — | — |
| `shadow_sanctum` | 1200 | 2 | 150 / 150 | 50 | 3×3 | 0 | no | `age_ii` | — |
| `shadow_ram_shed` | 1400 | 2 | 150 / 200 | 55 | 3×3 | 0 | no | `age_ii` | — |
| `shadow_spire` | 800 | 2 | 50 / 125 | 35 | 2×2 | 0 | no | `age_ii` | sight 24; attack 10 pierce, cooldown 2, range 18, windup 0.4, projectile `arrow`, targets units; detector 16 |

The tech and the abilities:

| Id | Numbers |
| --- | --- |
| `shadow_wraith_binding` | researched at the `forge` slot; 200 / 150; 45 s; requires `age_ii`; `effects` `[]` |
| `shadow_step` | `targetGround`; range 12; radius 4; cast 1.0 s; cooldown 40 s; `affects` `own_units`; `autocast` false; effect `teleport`, `exceptSlots` siege |
| `summon_wraiths` | `summon`; cast 1.0 s; cooldown 50 s; `autocast` false; requires `shadow_wraith_binding`; effect `spawn` `shadow_wraith`, count 3, lifetime 20 |
| faction | `forestStealth` stealthed, 3, `exceptSlots` siege; palette `#8A8C8E` / `#46505A` / `#5A4A7A` |

**What the page left to the data track, decided by D44** (each the owner's to change):

- **`model`:** `shadow/<id>` for all eight units; no file exists, so each is drawn as a capsule. Right for now: the art pass
  adds the files under those names.
- **`radius`:** by class, as the Malazan and the Whirlwind: 0.4 for the foot units (Thrall, Edur Warrior, Shadow Archer,
  K'risnan Sorcerer, Wraith), 0.7 for the mounted Aptorian Stalker and Hound of Shadow, 0.9 for the Edur Ram.
- **`windup`:** by attack kind: 0.3 s for every melee blow (the Ram's too, as the Battering Ram's), 0.4 s for the Archer's
  bow and the Sorcerer's magic.
- **`tags`:** worker / infantry / cavalry / caster / siege by slot, as the other factions; `biological` on the living,
  `mechanical` on the Ram. The Hound is `biological` only (a beast, as the War-dog), and the Wraith `infantry` only (a
  spirit: docs/01 2026-11-29 (c) (4)). No shipped tech applies by tag.
- **Projectiles:** the Archer's and the Spire's `arrow` (the Whirlwind's and the Teblor's bow and tower), the Sorcerer's
  `magic_bolt`; none added to `common/projectiles.json`.
- **`bonusVs`:** as "Unit notes" gives it: the Edur Warrior ×1.5 vs mounted, the Aptorian Stalker ×1.5 vs light, no other
  (the Archer carries none: its note gives the first shot, not a class bonus).
- **`palette`:** ash grey `#8A8C8E`, slate `#46505A`, dusk violet `#5A4A7A` (primary, secondary, accent), from "Art notes";
  the dark teal is left for a later art pass.

**Counter answers (the data track's proposal, the owner's call).** The shared rule gives the Shadow the answers in "How the
AI adapts". The proposal adds the Hound of Shadow (the Unique slot) where the design sends it, "run down anything that
tries to flee" and the soft back line: enemy Ranged and enemy Caster. It needs gap G14.

| Enemy slot | The shared rule gives the Shadow | Proposed |
| --- | --- | --- |
| Line | K'risnan Sorcerer, Edur Ram | K'risnan Sorcerer, Edur Ram |
| Ranged | Aptorian Stalker | Aptorian Stalker, Hound of Shadow |
| Shock | Edur Warrior | Edur Warrior |
| Caster | Aptorian Stalker, Shadow Archer | Aptorian Stalker, Shadow Archer, Hound of Shadow |
| Siege | Edur Warrior, Aptorian Stalker | Edur Warrior, Aptorian Stalker |
| Unique | none | none |

## Landing (D44-L)

BUG-2023: with the Shadow in the shipped data, a content row that rebuilds an older tree's data and pins its hash must take
the Shadow out first (`Content/ShadowShippedOff`). D44 moved the default-loop rows; D44-L moves the last three call sites, in
`QA/Content/D33TeblorRowQaStressTests` and `QA/Content/D34OrderQaStressTests`. Every Stress or Soak class under
`sim/Rts.Sim.Tests/Content/` and `QA/Content/` that asserts on or prints a `ContentHash()`, names `D33Hash` / `D34Hash` /
`MainHash`, or builds data through `Draw.DrawScenes.*` (none does after the fix), one class a line:

- `QA/Content/D33TeblorRowQaStressTests`: asserts a hash: run by name in Release, green.
- `QA/Content/D34OrderQaStressTests`: asserts a hash: run by name in Release, green.
- `Content/TeblorLandedShareReportTests`: asserts a hash (two copies' hashes differ): run by name in Release, green.
- `Content/D36TeblorOrderSearchReportTests`: prints a hash only / seats no Shadow and pins none: cannot move.
- `Content/D37TeblorNormalOrderReportTests`: prints a hash only / seats no Shadow and pins none: cannot move.
- `Content/D38ShippedOrdersReportTests`: prints a hash only / seats no Shadow and pins none: cannot move.
- `Content/D42TeblorPlanSearchReportTests`: prints a hash only / seats no Shadow and pins none: cannot move.
- `Content/DH10TeblorSwitchReportTests`: prints a hash only / seats no Shadow and pins none: cannot move.
- `QA/Content/D36TeblorOrderQaStressTests`: prints a hash only / seats no Shadow and pins none: cannot move.
- `QA/Content/D37TeblorNormalOrderQaStressTests`: prints a hash only / seats no Shadow and pins none: cannot move.
- `QA/Content/D38ShippedOrdersQaStressTests`: prints a hash only / seats no Shadow and pins none: cannot move.
- `QA/Content/D42OffBarQaStressTests`: prints a hash only / seats no Shadow and pins none: cannot move.
- `QA/Content/DH10TeblorOrderQaStressTests`: prints a hash only / seats no Shadow and pins none: cannot move.

## Decisions (D-R38)

The Producer's answers to the eleven open questions D-R38 returned (Q1-Q11, which lived only in that task's report), as
docs/01 "2026-11-15 (a)" item (3) settles them: Producer decisions the owner may revisit. One line a question, in docs/01's
order; the last is Q4. Where the page already reads that way, the line says where.

- "Taken damage" is any loss of hit points. Already so: "Faction bonus".
- `exceptSlots` is `["siege"]` only; the sim's summoned-unit task must show a Wraith is never hidden, else `summoned` joins
  the list. Already so: "Faction bonus" (the `forestStealth` block and the sentence under it).
- A Thrall stays hidden while it chops at a forest edge; flagged for the M8 balance pass.
  Already so: "Faction bonus" and the Thrall's Owner review description.
- The Edur Ram is a melee ram that hits buildings only. Already so: "Units", "Unit notes", "Against docs/02's template".
- The Hound of Shadow's `scale` is 1. Already so: the Units table's Scale column.
- Losing hit points breaks the Shadow Archer's stand-still stealth, and the +50% first shot is the Archer's alone, from
  either stealth (forest or stand-still). Already so: Schema gaps G1 and G2.
- The 7-Hound cap counts Hounds alive plus queued. Already so: Schema gap G4 (built so by M8-4).
- Shadow-step carries own units only: siege stays, Wraiths go. Already so: Abilities ("Shadow-step as built") and G5, built
  so by M8-5.
- The faction's `displayName` is "Shadow" and its bonus "Children of Shadow" (the owner's taste: it starts like the
  Teblor's "Children of the Mountains"). Already so: "Owner review (D44, shipped)" (D-R38 proposed it).
- The opening builds a Blackwood Forge because Wraith-binding is researched there. Already so: opening step 22.
- (Q4) The content checks that refuse another faction's names blank out the faction's own names first ("Edur Warrior"
  and "Warrior Lodge" contain the Teblor's "Warrior"); the units keep their names. Done in D-H9: `UnitContentTests` E
  and `BuildingContentTests` F.

**M8-3's readings the player-facing words depend on** (docs/01 "2026-11-18 (b)" (a)-(d) and "2026-11-20" (1), Producer
decisions the owner may revisit; recorded by D35). The Unit notes, Schema gaps G2 / G3 and the Owner review sentences of
the Archer and the Hound read this way:

- **The first shot is decided when the arrow lands.** The bonus applies when the Archer is Stealthed, and not Revealed, at
  the moment the hit's damage is worked out: an arrow when it lands (a melee blow when it is struck), not when it is
  loosed. An Archer hurt, moved (its stand-still stealth ends) or killed while its arrow flies loses the bonus on that
  arrow; being detected does not take it away. The landing reveals the Archer, so its next shot has none. Remembering
  "fired from hiding" on the arrow is a later task if play shows it matters.
- **A miss does not use it up.** A shot that misses does not reveal the Archer, so its next shot from the same stealth
  still carries the bonus.
- **From any stealth.** Forest, stand-still or an ability's stealth all give it; a building's attack never has it.
- **A pack counts the Hound's own player's Hounds.** Each hit counts the attacker's owner's other live Hounds of Shadow
  whose centre is within 8 m of its own (the edge counts), at the same moment as the first shot; an ally's Hounds, an
  enemy's, other units and the Hound itself do not count. At most three count: +10% each, +30% at most. A Hound trained
  this game step joins the count one step later.
- **The bonuses multiply** (a status's damage bonus x the first shot x the pack), each read fresh for every hit; none is
  stored.

## Questions for the Producer (D39, 2026-11-26)

Raised by D39 (the unit limit as built, BUG-1840 item 3), each with the developer's recommendation.

1. **docs/03 "For the data track (M8-4)" still says "no content check reads it yet"** (the table's Descriptions row).
   Since D39 `Content/UnitLimitText` reads the limit in a unit's description and holds it to `maxAlive`, both ways. It is
   the sim track's page, outside D39's files. Recommendation: the sim's next docs edit says "`Content/UnitLimitText` (D39)
   reads it: a stated limit must be the field's number, and a unit with the field must state it".
   **Answer** (docs/01 2026-11-27 (5)): docs/03 gains the sentence at the sim's clean-up.
2. **The limit's page pin is not in the readiness check.** `Content/UnitLimitPagePin.RowProblems` (the G4 row against the
   Hound's note and its Owner review sentence) runs in its own class, `Content/UnitLimitPinTests`; wiring it into
   `PagePinReadinessTests.Problems`, as D35 did for `HitBonusPagePin`, edits an existing file, outside this task's "new
   files" scope. Recommendation: the next data task that touches the readiness check adds the one line.
   **Done in D-H11** (docs/01 2026-11-27 (5)): `PagePinReadinessTests.Problems` calls `UnitLimitPagePin.RowProblems`.
3. **A pack with a limit never reaches it by training when the limit is not a multiple of the pack.** With `spawnCount` 3
   and `maxAlive` 7, training stops at 6 (6 + 3 is above 7), so "No more than 7 can live at once" is true but only a summon
   could make the seventh. The Hound's `spawnCount` is 1, so nothing on this page changes. Recommendation: no rule now; a
   future pack unit with a limit takes a multiple of its pack, or its description names the trained number.
   **Answer** (docs/01 2026-11-27 (5)): no rule now; the Hound's pack size is 1.

## Questions for the Producer (D41, 2026-11-28)

Raised by D41 (the teleport rule as built, BUG-1964 item 3), each with the developer's recommendation.

1. **The Summon Wraiths row would fail the ability check when it lands.** `AbilityContentTests` wants every Effect cell to
   say who it lands on ("own units" for a summon), "No effect on buildings", and a non-status effect by its kind's name
   ("Spawn"); the row says none of the three (read from the check's code, not run). D-R38's QA row reads only its number
   columns, so nothing is red today.
   Shadow-step's row now passes all three on a data copy. Recommendation: the data task that re-reads G6 / G7 rewrites
   the cell ("Spawn: 3 Wraiths beside the caster for 20 s, own units; needs Wraith-binding. No effect on buildings") and
   adds the same load-and-compare pin.
2. **G12's row and the AI section still say "the AI's cast rules know no teleport".** Since M8-5 the computer player skips
   a teleport ability on purpose (`AbilityManager`'s guard) until G12's rule exists, which "Shadow-step as built" states.
   G6-G14 were outside D41. Recommendation: the next data task that touches G12 writes "skips a teleport ability (M8-5's
   guard)".
3. **The Effect cell starts "Teleport:" because the check reads a non-status effect by its kind's name**, matched exactly.
   That is the check's general rule, not a wording chosen for the player (the cell is not player-facing). Recommendation:
   keep.

## Questions for the Producer (D43, 2026-11-29)

Raised by D43 (the Shadow page after M8-6), each with the developer's recommendation. No player-facing text changed in
D43: the Wraith's and Summon Wraiths' names and descriptions in "Owner review" are as D-R38 proposed them.

1. **Wraith-binding has no stat effect, and the Techs checks read a tech's effect from its `effects`.** With the grant
   carried by Summon Wraiths' `requires` (G7), the tech's `effects` list is empty (an empty list loads: D43's copy carries
   it). `Content/TechContentTests` C compares the Techs table's Effects cell ("K'risnan Sorcerer gains Summon Wraiths")
   with the phrases of the tech's effects, which are none, so it goes red the day the roster lands; B checks the faction
   upgrade line's head and then one phrase per effect, so it passes without reading the grant at all (both read from the
   check's code; not run, since the copy has no typed Techs rows for the Shadow). Recommendation: the roster task teaches
   both checks to read "<unit> gains <ability>" for every ability whose `requires` names the tech (the unit being the one
   whose `abilities` list carries it), both ways, with its own rows; the page keeps its cell.
   **Done in D44** (docs/01 2026-11-29 (c) (4)): `TechContentTests.Grants`, read by B and C, with rows of its own.
2. **Summon Wraiths' description fails the description check, which reads no spawn effect.**
   `AbilityContentTests.DescriptionProblems` takes an ability's numbers from its range, radius, cast, cooldown, duration
   and its damage, status and zone effects; a `spawn` effect's count and lifetime are not among them. On D43's copy the
   Owner review description gives two problems: "'3' has no unit word and is none of its data numbers" and "'20 seconds'
   reads as a duration, but its data duration is none" (run on the copy). Recommendation: the roster task adds a spawn
   effect's lifetime to the duration numbers and its count to the plain numbers, with its own rows; the description stays.
   **Done in D44:** `AbilityContentTests.DescriptionProblems` reads both, with rows of its own; the description ships as written.
3. **The Wraith's `tags`, `model`, `windup` and `radius` are not on the page.** docs/03 leaves them to the data track.
   D43's copy uses docs/03's `model` (`shadow/shadow_wraith`), `windup` 0.3 and `radius` 0.4, and `tags` `["infantry"]`.
   No rule reads a tag of the Wraith today (no shipped tech applies by tag). Recommendation: ship those four as the
   copy has them (a spirit, so no `biological`). **Shipped so in D44** (docs/01 2026-11-29 (c) (4)).
4. **The Wraith takes the Forge's two Armor upgrades.** A summon has its owner's techs and `siege: false` matches a
   summoned row (docs/03 "Implementation (M8-6)" A), so a Wraith summoned after Armor I and II has armor 2, not 0; the
   weapon upgrades miss it (they apply by attack type, and it strikes with `magic`). Recommendation: keep (a Wraith lives
   20 s; the page states it under "Summoned unit").
5. **docs/03's "Content tests" row names `Content/PagePinReadinessTests` as a check that reads every unit row as a template
   row.** It reads the pages only (its one data read is the faction list), and shadow.md keeps the Wraith in its own
   "Summoned unit" table, so nothing in it needs the summoned filter: it is green on D43's copy before and after.
   Recommendation: the sim's next docs/03 edit drops it from that row.
