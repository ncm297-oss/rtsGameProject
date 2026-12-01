# 02 — Game Design

This is the starting design. All numbers are first-pass and will be tuned in playtests; the
structure (slots, damage types, systems) is what matters now. Items tagged **[OPEN]** need the
owner's call. Everything else is the default unless someone objects.

Units: distances in meters (1 map cell = 2 m), time in seconds, speed in m/s. The sim converts
seconds to 50 ms ticks at load time.

## Core loop

1. **Gather.** Workers harvest Gold (finite mines) and Wood (forests) and carry it to a drop-off.
2. **Build.** Spend resources on houses (population), production buildings, and upgrades.
3. **Advance.** Research Age II at the Town Hall to unlock casters, siege, the unique unit, and towers.
4. **Fight.** Build an army whose composition counters the enemy's, take map control, expand to
   new gold, and destroy every enemy building.

A typical Normal match: first skirmishes around minute 5, Age II around minute 7-9, the
decisive fights between minutes 15 and 30.

## Faction template

Every faction fills the same seven unit slots and ten building slots, so the sim, AI, and UI are
written once. Factions differ through stats, one unique unit, one signature caster ability, one
faction bonus, and one faction upgrade. A new faction is JSON plus models, not new systems: a folder under
`game/data/factions/` and a line appended to the order in `common/factions.json` (M7-3). Beside the
seven, a faction may have summoned units (`"slot": "summoned"`, M8-6), which only its abilities make
and nobody trains (see "Ability system").

| Slot | Role | Default armor class | Counters | Countered by |
| --- | --- | --- | --- | --- |
| Worker | Gathers, builds, repairs | Light | — | Everything |
| Line infantry | Cheap melee core, holds the front | Heavy | Shock | Casters, siege splash |
| Ranged | Pierce damage from range, fragile | Light | Light units, casters, Giants | Shock |
| Shock | Fast flanker (cavalry or beast) | Mounted | Ranged, casters, workers | Line infantry |
| Caster | Warren magic, splash, one signature ability, detector | Light | Clumped Heavy units | Shock, ranged |
| Heavy / siege | Kills buildings, slow | Heavy | Buildings | Melee units |
| Unique | The faction's identity unit (Age II) | varies | varies | varies |

### Template baseline stats

Faction pages express their units relative to this line. Malazan stays closest to it and is the
balance reference.

| Slot | HP | Armor | Attack | Type | Cooldown | Range | Speed | Sight | Cost (G/W) | Pop | Train |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Worker | 40 | 0 | 4 | Melee | 1.5 | melee | 4.0 | 14 | 50 / 0 | 1 | 12 |
| Line | 120 | 2 | 10 | Melee | 1.5 | melee | 3.2 | 14 | 60 / 20 | 1 | 18 |
| Ranged | 55 | 0 | 8 | Pierce | 2.0 | 14 | 3.4 | 18 | 40 / 45 | 1 | 20 |
| Shock | 150 | 1 | 12 | Melee | 1.8 | melee | 6.0 | 16 | 90 / 30 | 2 | 26 |
| Caster | 60 | 0 | 9 | Magic | 2.2 | 12 | 3.2 | 16 | 100 / 50 | 2 | 30 |
| Heavy / siege | 220 | 4 | 50 | Siege | 5.0 | 24 | 2.2 | 18 | 200 / 150 | 3 | 40 |

Template bonuses: Line deals ×1.5 vs Mounted (D13 cut it to ×1.1 on 2026-10-11; the owner set it back to ×1.5
on 2026-10-14, D19). Shock deals ×1.5 vs Light. Casters splash
(radius 1.5 m) and detect stealth within 10 m. Siege engines with range have a 6 m minimum range
and 2.5 m splash.

"Melee" range means 0.5 m between the attacker's and target's edges. Unit collision radius is
0.4-1.0 m (never more than half a cell, which keeps pathfinding to one size class). Visual scale
can be larger than the collision radius.

## Economy

**Two resources: Gold and Wood** (decided 2026-10-02). Age of Empires' four (food, wood, gold,
stone) were considered; two keeps the economy UI, AI, and balance small. Factions may rename
resources for flavor in their display text (e.g. Teblor "Bloodwood" for wood).

| Rule | Value |
| --- | --- |
| Starting state | Town Hall, 5 workers, 200 Gold, 200 Wood, pop 5/10 (the Standard starting resources; High: 1,000 Gold, 1,000 Wood, M6-S6, "Game flow" 2) |
| Worker carry capacity | 10 (some factions differ: a worker type may carry its own amount, `units.json` `carry`, since M7-7; the Teblor Gatherer carries 15) |
| Gather rate | Gold 0.85/s, Wood 0.75/s while working at the node (raised from 0.7 / 0.6 on 2026-10-16, the owner's playtest note: gathering felt slow) |
| Gold mine | 2 mines of 2,500 at each start location; 2 mines of 2,000 at each expansion |
| Tree | 100 Wood each; the cell becomes passable when a tree is depleted |
| Drop-off | Town Hall (Gold + Wood) and Camp (Gold + Wood), once finished: a construction site is not a drop-off (M6-SH2, BUG-1520) |
| Population | Town Hall +10, House +8, hard cap 100 |
| Pop costs | Integers or half-steps (Andii use 1.5); stored internally as half-pop integers. A queue item that spawns several units (the Teblor war-dog pack: 3) costs each unit's pop, all reserved when the item starts, so it starts only with room for the whole pack |
| Unit limit | A unit type may carry a limit of its own (`units.json` `maxAlive`, since M8-4; the Shadow's Hound of Shadow: at most 7). Counted per player: its live units of the type, however they were made, plus the units its queued items of the type will spawn (a pack item counts its whole pack). Training another would pass the limit: the order is refused, nothing is paid, and the button reads "Limit reached". A cancelled item or a death frees a place at once; an item already queued always completes; a unit made another way (an ability's summon) counts but is never stopped. The computer player trains other units while one type is at its limit, and a build-order step for that type counts as done. No shipped unit has a limit yet |
| Mine crowding | No hard cap; workers queue at a mine's edge. Revisit if 20 workers on one mine feels wrong. A worker queued behind a mate stops only once it is in reach of the mine or drop-off (since M6-S10: before, a mate working beside a Keep could hold a returning worker out of reach for a minute) |
| Gatherer overlap | Two of a player's workers that are both on a gather loop (walking to the node, working, walking back, delivering) may overlap a share of their touching distance: `rules.json` `gatherOverlap`, 0 to 0.75. **Shipped at 0.5 since M6-S10** (owner request 2026-11-14; built and measured in M6-S9, docs/03 "Implementation (M6-S9)" / "(M6-S10)"). What a player sees: gatherers on a crowded mine or tree line stand and pass about half as far apart as other units, so a 16-24 worker mine is noticeably busier and banks more (24 Laborers on one mine: about 4,000 gold in 5 minutes against 3,600 with the overlap off). Armies, idle workers, builders and enemies keep today's separation |

Workers return cargo to the nearest finished drop-off automatically and resume gathering. A drop-off still being built
does not take a load: a loaded worker beside its own site walks on to a finished drop-off, and with none finished it waits
where it stands with its load and delivers once one is finished (the site included); a damaged or repairing drop-off still
takes loads (the owner's playtest bug, M6-SH2, BUG-1520). A worker with no drop-off of its own at all, finished or being
built, stops with its load as before. A worker ordered to a depleted node looks for the nearest node of the same type
within 20 m.

## Buildings

Ten slots per faction, same function across factions, different names and models. The original
plan listed nine; a **Camp** was added because workers need a drop-off near forests and
expansions, and making them build a full Town Hall for that is wrong for an AoE-style economy.

| Slot | HP | Armor | Cost (G/W) | Build | Footprint | Provides | Requires |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Town Hall | 2400 | 2 | 275 / 275 | 90 | 4×4 cells | +10 pop, drop-off, trains Worker, researches Age II | — |
| House | 500 | 1 | 0 / 50 | 20 | 2×2 | +8 pop | — |
| Camp | 600 | 1 | 0 / 75 | 25 | 2×2 | Drop-off | — |
| Infantry Hall | 1200 | 2 | 0 / 150 | 40 | 3×3 | Trains Line | — |
| Ranged Hall | 1200 | 2 | 0 / 150 | 40 | 3×3 | Trains Ranged | — |
| Shock Hall | 1200 | 2 | 75 / 150 | 45 | 3×3 | Trains Shock | Infantry Hall |
| Forge | 1000 | 2 | 100 / 100 | 40 | 3×3 | Upgrades | — |
| Caster Hall | 1200 | 2 | 150 / 150 | 50 | 3×3 | Trains Caster | Age II |
| Siege Works | 1400 | 2 | 150 / 200 | 55 | 3×3 | Trains Heavy/siege | Age II |
| Watch Tower | 800 | 2 | 50 / 125 | 35 | 2×2 | Attack 10 pierce / 2 s, range 18; sight 24; detector 16 m | Age II |

- Armor was halved and rounded down in D19 (2026-10-15, the owner's lever set (C): Town Hall and Watch Tower 5 → 2,
  House and Camp 3 → 1, the halls and Forge 4 → 2), so armies raze buildings faster (see "Combat").
- The unique unit trains at whichever hall fits it (stated on each faction page) and needs Age II.
- Several workers can build one structure. Build time with *n* workers is `t × 3 / (n + 2)`
  (Age of Empires' formula: diminishing returns).
- Workers repair damaged buildings at 50% of the build rate for 25% of the original cost,
  scaled by damage.
- Placement: footprint cells must be passable, unoccupied by buildings, resources, or units that
  can't step aside, and explored by the player.
- A destroyed building leaves rubble (visual only) and frees its cells.
- **Walls are deferred** (see [01-vision.md](01-vision.md#explicitly-out-of-scope-later-maybe)).

## Tech

### Ages

- **Age I** at start. **Age II** researched at the Town Hall: 400 Gold / 200 Wood, 60 s.
  Requires finished buildings in two different slots (any two of Infantry Hall, Ranged Hall,
  Shock Hall, Forge): two production halls, or one hall and the Forge.
- Age II unlocks: Caster Hall, Siege Works, Watch Tower, the unique unit, level II Forge
  upgrades, and the faction upgrade.

### Forge upgrades

| Upgrade | Effect | Level 1 | Level 2 (Age II) |
| --- | --- | --- | --- |
| Melee Weapons | +1 / +2 attack for melee units | 100 G / 50 W, 30 s | 175 G / 100 W, 40 s |
| Ranged Weapons | +1 / +2 attack for pierce units and towers | 100 G / 50 W, 30 s | 175 G / 100 W, 40 s |
| Armor | +1 / +2 armor for all non-siege units | 125 G / 50 W, 35 s | 200 G / 125 W, 45 s |
| Faction upgrade | One per faction, see faction pages | — | 200 G / 150 W, 45 s |

An upgrade that adds hit points raises both the maximum and the current hit points of the player's living units by the
same amount when it finishes (a Zealot at 41 / 63 becomes 61 / 83); units made later start at the new maximum.

## Combat

### Stats

Every attacker has: HP, armor (flat), armor class, attack value, damage type, cooldown, range,
wind-up (time from start of attack to the damage point, default 0.3 s melee / 0.4 s ranged), and
optional splash radius, minimum range, bonus multipliers vs armor classes, and a friendly-fire flag.
What an attack may target is `attack.targets`: `units`, `buildings` or `all` (the default); the Battering Ram is
`buildings` (M4-2a).
A unit's `scale` (0.5-3.0, default 1) only changes how big it is drawn, and what is drawn around it (selection ring, hp bar,
corpse); its collision radius, and what a click or a drag-box selects, stay the radius (M7-V1).

### Damage formula

```
raw     = attack × typeMultiplier[damageType][armorClass] × bonusVs[armorClass]
damage  = max(1, round(raw) - armor)      // Melee, Pierce, Siege
damage  = max(1, round(raw))              // Magic ignores armor
```

### Damage type × armor class

| Type ↓ / Class → | Light | Heavy | Mounted | Giant | Structure |
| --- | --- | --- | --- | --- | --- |
| Melee | 1.0 | 1.0 | 1.0 | 1.0 | 0.7 |
| Pierce | 1.25 | 0.6 | 1.0 | 1.25 | 0.35 |
| Siege | 0.5 | 0.75 | 0.5 | 0.75 | 3.0 |
| Magic | 1.0 | 1.25 | 1.0 | 1.25 | 0.6 |

- **Light:** workers, archers, casters, most unarmored units.
- **Heavy:** armored infantry and siege engines.
- **Mounted:** cavalry, beasts, and other fast units.
- **Giant:** Teblor and other huge creatures. Big targets: pierce and magic hurt them more.
- **Structure:** buildings and towers. The Structure column was melee 0.4, pierce 0.2, magic 0.4 until D19
  (2026-10-15, the owner's lever set (C) from D18's kill-time report, together with every building's armor halved).
  Damage still floors at 1, so a few weak ranged units stay slow against halls by design.

Worked example: a Crossbowman (9 pierce, ×1.3 vs Heavy) shooting Raider line infantry (Heavy,
armor 1): `9 × 0.6 × 1.3 = 7.0 → 7 - 1 = 6` damage per bolt.

### Projectiles

Ranged attacks spawn a projectile at the damage point. Arrows and bolts fly at 25 m/s. A shot at
a unit moving no faster than the projectile's **lead speed** (data, 5 m/s: every foot unit, not
cavalry) is **led**: aimed at where that unit will be when the shot lands, and kept on it while
in flight. A shot at a faster unit (cavalry) flies toward the target's position *at the moment of
firing*. On arrival, the projectile hits if the target is still within its collision radius +
0.3 m of the impact point, otherwise it misses and lands. So fast units moving across the line
of fire can dodge long shots; slow units never do by walking (2026-10-08, BUG-0183, Producer
decision; see docs/03 "Implementation (M4-2b)"). Catapults and thrown munitions are
ground-targeted lobs (12 m/s) that always explode at the impact point.

### Splash and friendly fire

Splash damage is 100% within 40% of the radius and falls off linearly to 50% at the edge. Attacks
flagged **friendly fire** (Sappers, Catapults) also hit own units in the radius, at 50% damage, and an
ally's units the same way (M6-S4). Friendly fire never damages buildings, own or an ally's.

### Flying units

Only the Andii Great Raven flies in v1. Flying units ignore terrain and pathing, and can only be
attacked by pierce attacks, magic, and towers (no melee, no siege). They use the Light armor class.

### Death

Dead units are removed from the sim at once. Views play a death animation and leave a corpse for
10 s (visual only). Killing blows emit an event used for stats and for "on death" effects
(e.g. Zealot martyrdom).

## Abilities and status effects

### Ability system

Every caster has one signature ability; some units and upgrades add more. In v1 abilities have a
cooldown but **no mana**.

| Kind | Targets | Examples |
| --- | --- | --- |
| Target unit | One unit in range | (reserved for later heroes) |
| Target ground | A point in range, effect in a radius | Telas Fire, Sandstorm, Darkness, Shadow-step, Cusser |
| Self / aura | Area around the caster | Blood-oil Frenzy |
| Summon | Spawns temporary units | Summon Wraiths |

Each ability is data: `kind, range, radius, castTime, cooldown, duration, effects[]`. Effects are a
small fixed vocabulary: `damage`, `applyStatus`, `createZone`, `teleport`, `spawn`. New abilities
combine these; a new effect type is a code change and needs a design reason. A `damage` effect
says per effect whether it also reaches enemy buildings and what fraction of it the caster's own
units take (friendly fire; never own buildings), e.g. the Cusser. A `teleport` effect moves the
caster and its owner's units within the radius of it to the target point in an instant, keeping
their formation (named slots, e.g. siege, can stay behind; a unit whose spot is blocked takes the
nearest free cell); it is an ability's only effect, e.g. Shadow-step. A shot already flying at a
unit the teleport moves loses it: it lands where it was aimed and hits nothing (no splash either),
as a shot whose target died in flight; a unit left where it stood keeps its incoming shots
(BUG-1936, since M8-6).

A `spawn` effect (on a summon) makes temporary units: free, no population, gone at the end of
their lifetime. It may name an ordinary unit of the faction or a **summoned unit**, a unit row
with `"slot": "summoned"` (since M8-6; the Shadow's Wraith): such a unit is outside the seven
template slots, nobody trains it (it has no producer, cost, pop, train time, `requires` or limit),
and only a spawn effect of its own faction makes it. It is no worker and no siege, it takes its
owner's upgrades like any unit, and the computer player neither trains it nor counts it in its
memory of the enemy army.

An ability may need research or a building first (`requires`, since M8-6; the Shadow's Summon
Wraiths after Wraith-binding): the same list a unit has, techs and the player's own finished
buildings. While it is unmet the ability can't be cast (the order is refused, nothing is spent,
the cooldown doesn't move) and the computer player leaves it alone. It is tested when a cast
starts and never after, so a cast already under way finishes even if the required building falls.

Casting: the player selects the ability (hotkey or button), then clicks a target. If several
casters are selected, only the one nearest the target casts. Abilities flagged `autocast` can be
toggled with right-click on the button (AI always manages its own casting).

### Status effects

| Status | Effect | Typical source |
| --- | --- | --- |
| Stealthed | Invisible and untargetable to enemies without detection | Shadow forest stealth, Shadow Archer |
| Revealed | Cannot be stealthed (overrides Stealthed) | Attacking from stealth, detector abilities |
| Slowed | Movement speed × (1 - magnitude) | Sandstorm, War-dog passive, Frenzy aftermath |
| Frenzied | Attacks faster: the attack cooldown is divided by 1 + the strength; the wind-up is unchanged; only the strongest counts | Zealot passive |
| Blood-oil Frenzy | Attacks faster: the attack cooldown is divided by 1 + the strength; the wind-up is unchanged; only the strongest counts; its own attacks deal +20% damage; when it ends: Slowed 20% for 4 s | Blood-oil Frenzy |
| Regenerating | +HP per second; a faction's regeneration starts only once the unit has gone its delay without taking damage (every hit restarts the wait), while a Regenerating status heals through it | Andii and Teblor passives |
| Blinded | Sight radius 2 m; can't acquire or attack targets more than 3 m away | Sandstorm, Darkness |
| Burning | Damage over time (magic) | Telas Fire |

Stacking rule: reapplying the same status refreshes its duration and keeps the stronger
magnitude. Different statuses stack freely.

### Zones

Zones are persistent ground areas (circle, duration, owner) that apply statuses to units inside
every tick and can modify vision. Darkness (Andii) and Sandstorm (Whirlwind) are zones. A unit keeps
a zone's statuses for their duration after it leaves (Sandstorm: 1 s). A zone that hides its contents
is seen into only by its owner and by an enemy's own units standing inside it, as far as they see.
A unit is inside a zone when its centre is within the radius (the edge counts): the same test decides
whether the zone's statuses take it and whether the zone hides it (the ground is hidden cell by cell).

### Unit passives

A unit type may carry up to four passives, one of each kind, all data: **while below a share of its hit points** it has a
status (the Zealot's Frenzy of the Apocalypse); **when it dies** its own units of listed types near it take a status
(Martyrdom); **each hit it lands** gives the surviving victim a status (the War-dog's Hamstring); and **near its own**
(the Hound of Shadow's Pack Hunter, docs/01 "2026-11-18 (b)" (c)): each of its hits deals +10 % for each other unit of
the listed types its owner has within 8 m, at most +30 % (step, reach and cap are data). The count is taken at the same
moment as the first shot from stealth (a blow when struck, a shot when it lands): the attacker's owner's other live units
whose centre is within the reach of the attacker's centre (the edge counts); an ally's units, enemies, other types and the
attacker itself do not count, and a shot whose shooter has died has no bonus.

When several damage bonuses apply to one hit they multiply: the Blood-oil Frenzy's x the first shot from stealth x the
pack's (a Frenzied Hound with two others near, hitting from stealth, would deal 1.2 x 1.5 x 1.2 = 2.16 times its attack).
Each is read fresh for every hit; none is remembered.

## Stealth and detection

- A stealthed unit is invisible and cannot be targeted by an enemy player unless it stands inside
  the detection radius of one of that player's detectors **and** in a cell that player can see.
- Detectors: Watch Towers (16 m), all casters (10 m), the Andii Great Raven (14 m).
- **Proximity:** any enemy unit within 3 m of a stealthed unit detects it (like a detector, only in a
  cell that player can see). This keeps stealth beatable before Age II, when no faction has towers or
  casters yet.
- Attacking or casting reveals the attacker for 3 s (the Revealed status): from the moment its attack
  lands or its cast resolves, refreshed by each. Revealed overrides Stealthed. Summoned units can't be
  stealthed.
- Stealth sources: Shadow's faction bonus (forest stealth), the Shadow Archer's stand-still
  stealth. Other factions have no stealth.
- **Forest stealth** (Shadow's "Children of Shadow"; docs/01 "2026-11-14 (d)"):
  - "In or next to a forest cell" means the unit's own cell or one of the 8 cells round it holds a standing
    tree. A felled tree stops counting, and the stealth ends the tick the unit is no longer beside one.
  - "Hasn't attacked or taken damage for 3 s" counts from the moment its attack lands or its cast resolves
    (the moment the Revealed rule uses) and from any loss of hit points. The 3 s is a number of the
    faction's bonus in its data, separate from the 3 s reveal time.
  - Gathering is not attacking: a worker chopping at a forest edge stays hidden (flagged for the M8 balance
    pass).
- **Stand-still stealth** (the Shadow Archer's "Shadowed"; docs/01 "2026-11-17 (b)"), a unit type's own rule, anywhere:
  - The unit is Stealthed once 3 s (a number of its unit type in the data) have passed since each of: its position last
    changed, its attack last landed or its cast last resolved, and it last lost hit points (a hit that takes none does not
    count).
  - "Without moving" means its position did not change, whatever the cause: a walk, a chase, or being pushed aside by
    another unit all restart the 3 s. Turning on the spot does not. Any move ends the stealth at once (the next tick).
  - Attacking or casting from stealth reveals it as any stealthed unit (above); losing hit points ends the stealth at
    once. Detection is the same as for any stealthed unit. A summoned unit never gets it.
  - A unit under both the forest bonus and its own stand-still rule is hidden while either holds; an ability's stealth on
    it keeps its own duration.
- **The first shot from stealth** (the Shadow Archer's +50 %; docs/01 "2026-11-18 (b)" (a), (b)), a unit type's attack field,
  from any stealth (forest, stand-still, an ability's):
  - A hit deals +50 % (a number of the unit type's attack in the data) when its attacker is Stealthed, and not Revealed, at
    the moment the hit's damage is worked out: a melee blow when it is struck, a shot when it lands (the moments the
    Blood-oil Frenzy's bonus is read). The landing reveals the attacker (above), so its next hit has no bonus.
  - A shot in flight follows its shooter: if the shooter is no longer Stealthed when the shot lands (it lost hit points,
    it moved and its stand-still stealth ended, another of its own hits revealed it, or it died) the shot lands without
    the bonus. Being detected does not remove it: it follows the Stealthed status, not whether the enemy sees the unit.
  - The bonus reaches a hit on a building and every unit and building the same shot splashes. A building's attack never
    has it.
- Stealthed friendly units render semi-transparent for their owner.

## Vision and fog of war

- Three states per cell, per player: **unexplored** (black), **explored** (terrain and last-seen
  buildings shown, darkened), **visible** (everything shown).
- Vision is circular from each unit and building (sight radius). No line-of-sight blocking by
  terrain in v1.
- Buildings see 12 m unless their row in "Buildings" says otherwise (`buildingSight` in
  `rules.json`); the Watch Tower sees 24 m. The faction pages list each building's sight.
- Enemy buildings seen once stay visible as "last known" ghosts in explored fog until the cell is
  seen again.
- Vision modifiers: Darkness and Sandstorm zones hide their contents from enemies outside them
  and blind enemies inside them; an ally's zone neither hides nor blinds (M6-S4). High ground limits vision from below
  (next section).
- **Allies share vision** (M6-S5): a player sees every cell, unit and building any ally sees, and always sees its allies'
  own units and buildings (a stealthed one too: stealth hides a unit only from enemies). Explored ground is shared: what
  any ally has explored is explored for the whole team (so a player may build there). An enemy building either ally sees
  becomes a last-known ghost for both; an ally's building is never a ghost (it is always seen). A stealthed enemy one ally
  detects is detected for the whole team. A high-ground reveal shows the attacker to the victim's whole team. Zones keep
  their M6-S4 rules (an ally's Darkness or Sandstorm neither hides nor blinds); a unit inside an enemy's zone is seen by
  the team where a unit of any ally standing inside that zone sees it. A player without an ally (team 0) sees only through
  its own eyes, as before. An ally that is out lends its last sight until the next fog update (within 4 ticks), as a dead
  unit's circle lasts until then (Producer decision 2026-11-05, BUG-1046).

### High ground

**StarCraft 2 style, in v1** (decided 2026-10-02).

- Terrain has discrete **elevation levels** (4 m apart; maps use levels 0-2). Plateaus connect
  through **ramps** (passable; a ramp's mean slope is 30° or less, and its first and last cells are
  drawn a little steeper, 31°: M6-SH4, BUG-1958). Plateau edges, far steeper, are impassable and read
  as cliffs.
- Every cell stores its level in the map data. Ramp cells count as the **lower** level they
  connect to.
- A unit or building sees a cell only if that cell's level is **at or below its own level**.
  Low ground can't see up onto high ground.
- Exceptions: flying units see every level; a cell within 4 m of the viewer is always visible
  (you can see the lip of the ramp you're standing under); vision from your own units already on
  the high ground works normally.
- Attacking from high ground **reveals the attacker** to the target's owner for 2 s, so the low
  side can shoot back or retreat instead of dying to an invisible enemy. That is the only reveal for an ordinary unit: a
  same-level attacker outside every sight circle of the target's owner stays unseen (and can't be shot back at). A
  stealthed unit is Revealed for 3 s whenever its attack lands or its cast resolves ("Stealth and detection"), which shows
  it to every enemy whose sight covers its cell.
- No damage bonus in v1. An Age of Empires-style elevation damage bonus is a possible tuning lever
  later; it would be a single number in `rules.json`.
- Consequences to design around: towers and ranged units on high ground are strong; spotting
  high ground (Great Raven, Aptorian Stalker, a unit walking up the ramp) matters; the AI scouts
  ramps before attacking up them.

## Map and terrain

| Rule | Value |
| --- | --- |
| Size | 128 × 128 cells, 1 cell = 2 m (256 m × 256 m) |
| Elevation | Heightmap with discrete levels (0-2, 4 m apart) joined by ramps; a ramp's mean slope is 30° or less (its end cells drawn at 31°) and plateau edges are impassable, so they act as cliffs and ramps as chokepoints (discrete terraces: a level change without a ramp is a cliff) |
| High ground | Low ground can't see up (see [High ground](#high-ground)) |
| Trees | Block movement, choppable for wood, grouped into forests |
| Water | Optional lakes: impassable cells, decorative |
| Gold | 2 mines per start location, 2 per expansion, 1-3 expansions per player (Pale Hills gives one per camp: gold is scarce there by design, M6-S8) |
| Layout | Symmetric for 2-4 players (mirror or rotational) |
| Maps | Seeded procedural generator + 3 hand-tuned maps shipped |

Biomes give flavor through palette, props, and tree types: **Raraku** desert (sand, scrub,
rock outcrops, sparse palms), **Genabackis** forest (dense conifers, hills), **Seven Cities**
steppe (grass, rolling ground, river beds).

Shipped maps (working titles):

| Map | Players | Biome | Character |
| --- | --- | --- | --- |
| Raraku | 2 | Desert | Open center, few forests, long sightlines; favors Whirlwind |
| Pale Hills | 4 | Forest | Dense woods with paths between; favors Shadow ambushes |
| Vathar Crossing | 2-4 | Steppe | A river of slopes with fords as chokepoints |

The hand-made maps are files under `game/data/maps/` (one JSON file a map: a text heightmap of levels 0-2 with its ramps,
the start locations, the gold mines and the forests, and a player-facing name and description), picked by their id instead
of a seed and hashed with the rest of the data, so a save or a recording of a match on one names the map. A recording
rebuilds the map from its id; a save names it by id only, its terrain loading from the save's own stored heightmap (as for
a generated map), so the id is a label there, kept true by the data hash in the save's header (M6-SH1, BUG-1054). Each
must keep the generator's start rules (every start on one level, at least half the map apart, two mines and a forest
beside it). All three ship: Raraku (M6-S7), Pale Hills and Vathar Crossing (M6-S8, each laid out as one quarter mirrored
across both axes); Raraku's layout is a placeholder. The skirmish setup's Map list offers every shipped map file ("Game flow" 2,
M6-V18).

## Controls and camera

| Input | Action |
| --- | --- |
| Left-click / drag | Select / box select (a click on a gold mine or a tree selects it and shows what is left) |
| Shift + click / drag | Add to or remove from selection |
| Double-click, or Ctrl + click | Select all units of that type on screen |
| Right-click | Context command: move, attack, gather, build/repair, set rally point |
| A + click | Attack-move |
| S | Stop |
| H | Hold position |
| M + click | Move (ignore enemies) |
| P + click | Patrol |
| Shift + any command | Queue the command, up to 8 a unit (after an ability key, Shift + click keeps the ability armed for the next cast); see "Queued orders" below |
| Ctrl + 1-9 | Assign control group (units, or a building) |
| Shift + 1-9 | Add selection to control group (a selected building replaces the group) |
| 1-9 | Select group (its units, or its building with its command card); double-tap to center the camera on it |
| Tab | Cycle subgroups within a mixed selection (command card follows) |
| Q W E R | Abilities of the active subgroup |
| B / V | Worker build menu: basic (Age I) / advanced (Age II) |
| F1 | Select idle worker (repeat to cycle) |
| F2 | Select all army units |
| Space | Jump camera to the last alert |
| Backspace | Cycle Town Halls |
| Esc | Cancel current targeting / close menus |
| F10 | Game menu (pause, save, load, settings, quit) |

**Grid hotkeys:** building production cards and worker build menus use the full 5×3 grid
(`Q W E R T / A S D F G / Z X C V B`). They never conflict with A/S/H because those cards have no
unit commands. All keys are rebindable: **Settings → Keybinds** lists the orders, Tab, B / V, the control group digits and
the 15 grid keys; click a key and press the new one. Esc, Shift / Ctrl / Alt, the camera's arrow keys, Space, F10 and F12
stay fixed, and a key another command (or grid key) already uses is refused with a line saying which. A control group digit or
Tab never shares a grid key (with a building selected the digit must still recall its group). Mouse buttons and the
camera keys are not rebindable yet.

**Queued orders (Shift):** Shift + any unit order adds it to the end of each selected unit's queue instead of
replacing what it does: move, attack-move, attack (a unit or a building), gather, build, repair, an ability (at a point,
or a no-target one such as a frenzy), stop and hold position. A unit holds at most **8** queued orders; a ninth is
ignored (a Shift-placed building for a worker whose queue is full is refused with the "no" sound, and the ghost stays
up; a ninth order that still reaches a full queue plays the "no" sound and shows "Orders full" over the unit). A unit
starts its next queued order when it has finished what it is doing (arrived, the target is dead, the
building is up, the cast is done); stop and hold position end the queue. **A queued building that can't be started at
its turn** (not enough gold or wood by then, the site taken, units in the way, ...) is dropped: the "no" sound plays and
a short line over the worker says why, in the build ghost's words ("Can't afford", "Blocked", ...), for about two and a
half seconds (M6-V27). Other queued orders that are dropped at their turn (a move to nowhere, a gather whose node is
gone) are not announced yet. **A queued order behind a gathering worker
waits for its current trip only:** a worker walking out to its node with nothing carried starts the queue at once; one
working at its node or walking back loaded fills up as usual, delivers the load and then starts the queue instead of walking
out again; with no finished drop-off of its own standing (a site does not count) it starts the queue at once and keeps
what it carries. The last gather in
a queue loops as usual. **A queued gather with more orders behind it makes exactly one trip and then the queue goes on**,
wherever the worker stands when it starts it (Producer decisions 2026-11-15 (c) and 2026-11-30 (b), owner may revisit;
BUG-1490): it walks to the node, fills up, walks back and delivers, then starts its next order. If the node runs out before
the load is full, it delivers what it carries and goes on (it is not sent to another node); if the node is gone when it
gets there and it carries nothing, it goes on at once; with no finished drop-off of its own it waits with its load as any
worker does, and the queue waits with it. A new order given without Shift, a stop, or the worker's death ends the trip.
Two queued gathers in a row make one trip each.
**Buildings:** with the build menu's ghost, the first Shift-placed building is queued behind what the worker is doing
(walking, fighting, building, repairing, orders it already has queued, or gathering) and an idle worker starts it at
once. Behind gathering it waits for the trip in hand only, as above: a worker walking out to its node with nothing
carried starts the building at once, one working at its node or walking back loaded delivers its load first and then
goes to build, and one with no drop-off of its own standing starts at once and keeps what it carries. A placement
without Shift still makes a gatherer drop what it is doing and build at once. Every further Shift placement is queued
behind the previous one, and clicking the spot you just placed again does nothing. A Shift placement for a worker whose
queue is full (counting orders given a moment ago that have not reached it yet) is refused with the "no" sound. **What you see:** for each selected unit
of yours, a thin line runs from the unit through its current destination and each queued point, with a small marker at
every queued point, coloured by order (move green, attack-move orange, attack red, gather gold, build blue, repair teal,
ability violet; stop and hold position are a wider ring at the point before them, and a second one at the same point,
from the same unit or another selected one, is the next ring out). Units sharing a point share its marker. Markers, rings and lines grow when the camera is zoomed out,
so they stay readable at the farthest zoom. A queued attack on an enemy you cannot see shows no marker or line to it
until you see it again, and none once it is dead. Nothing is drawn for units that are not yours. The queue is also drawn
while watching a replay (your seat's units).

**Resources on click:** a left click on a gold mine or a tree selects it alone (no command); the selection panel shows its
name and how much is left ("2500 Gold left"), live while you see it, else the amount you last saw ("Last seen: ..."). A
node you see emptied or felled drops out of the selection.

**Camera:** fixed pitch about 55°, no rotation (readability), zoom with the scroll wheel between
about 20 m and 60 m from the ground. Pan with screen edges, **arrow keys**, and middle-mouse drag.
(The plan said WASD; that collides with A, S, and grid hotkeys, so arrows it is. Not rebindable yet.)
The edge band is 8 pixels on every side, the window's last pixel row and column included. While a match runs
unpaused in the focused window the cursor is **confined to the window** (so the edges pan even with a second monitor
beside it); a menu, the pause menu, the match-over banner or Alt-Tab frees it. A setting turns this off.

**Control groups** hold units or one building, never both (a selected building is always alone): Ctrl or Shift + digit
with a building selected makes that building the group; with units, Ctrl replaces and Shift adds as usual, and a
building in the group goes. A razed or cancelled building drops out of its group.

**Minimap:** bottom-left. Left-click jumps the camera, right-click issues a move or attack order,
Alt + click pings. Shows terrain, fog, resources, units as dots in player colors, and alerts.

**HUD layout (StarCraft style):** resources and population top-right, game clock and menu
top-center, minimap bottom-left, selection panel bottom-center (portrait, stats, multi-select
grid, production queue), command card bottom-right (5×3). Alerts ("Your base is under attack")
show text, a minimap ping, and a sound. An alert is raised when one of your buildings ("Your base is under attack") or
units ("Your units are under attack") loses hit points, at most one per 30 m per 10 s; off screen it shows its text for
4 s at the top centre, on screen only the ping (3 s) and the sound. Space jumps the camera to the last one. Combat sounds
(blows, shots, deaths, razing, spells) play only for what you see on screen, at most four starting in any 100 ms; your
own cues (select, order, refused, building placed or finished, unit or tech ready, alert) always play. While a spent
match's draw clock runs, its countdown line sits at the top centre under the alert text ("Game flow" 4; M6-V29).

## AI opponent

- Three difficulties:
  - **Easy:** thinks every 2 s, follows its build order slowly, attacks with small waves, doesn't
    micro, uses abilities, expands late.
  - **Normal:** fair play at a relaxed pace, follows the build order on time, uses abilities,
    doesn't focus fire or pull back wounded units.
  - **Hard:** fair play with tighter decisions (thinks every 0.5 s, focus fire, pulls back wounded
    units, good ability use) plus a **40% gather bonus**, shown in the skirmish setup.
- Behaviors in priority order: defend the base when attacked → follow the build order → keep
  producing workers and army → expand when safe → scout → send attack waves → rebuild losses.
- The defense is sized by the threat: the AI answers raiders with defenders worth 1.5× their gold + wood cost (at least
  150), from the units at home first (nearest the trouble first), then from its attack wave's members nearest its Town
  Hall as long as the members left keep the wave's start threshold (`attack.minArmyPop` / `minArmyCost`, so a wave sent
  above it gives its surplus), and calls the whole wave home only when the raid is worth more than that or its Town Hall
  is hit and below half hp (`rules.json` `ai.defendRatio` / `defendMinValue` / `recallHallHp`; built in M5-4f; wording
  aligned with [03 Implementation (M5-4f)](03-technical-design.md#implementation-m5-4f) on 2026-10-17, BUG-0871).
- The AI finishes the match: once it knows no enemy building (every one razed, or out of sight with nothing left of it in
  its memory of the map; a defeated player's buildings, gone with its defeat, are forgotten at once, since every player is
  told who is out) and has sent at least one wave, it **hunts** with its whole army, whatever its size. A wave on its way to
  a defeated player's remembered building turns into a hunt. The army goes to
  where the AI last saw an enemy unit (a worker counts) if that was at most `rules.json` `ai.huntMemory` (120 s) ago, else
  it sweeps the map (the centres and the corners of the scout's grid, every second pass the midpoints between them instead,
  plus the map's edges and corners, from the point nearest the army, then always the nearest one not yet walked to or seen;
  once it reaches the map's edge it walks the whole border round once), and turns at once toward any enemy unit it sees,
  except an enemy soldier within `rules.json` `ai.defendRadius` (48 m) of its own Town Hall: that one is its base
  defense's to answer (the defense may still pull hunters home, or call the whole hunt home, as below), and the hunt keeps
  its leg (M6-S16, BUG-1932, docs/01's 2026-11-28 (d) row (3): a side raided every few minutes used to walk its hunt home
  after every raid). Enemy workers by its hall and enemy units anywhere else are still followed, and a side with no
  building left has no defend radius and follows every sighting.
  From its second hunt of the match on, it first looks at the start locations no player holds (or a defeated player's),
  nearest first, where a beaten side's last depot and workers often stand, then an enemy's own start (M5-H6, BUG-1157 /
  BUG-1162). A hunt that begins within `ai.huntMemory` (120 s) of the last hunt's find going (a building it found and razed)
  keeps the places the last hunt already looked at and looks round where that building stood first, not at the start
  locations (M6-S14, BUG-1661: a remnant beside the find used to wait for a whole new lap of the map). Likewise a hunt that
  a raid on its base calls home is resumed, not restarted, when the next hunt begins within `ai.huntMemory` of the raid's
  end: the places it already looked at stay looked at and it goes on nearest-first from where the army stands, not at the
  start locations (M6-S15, BUG-1855: a side raided every few minutes used to send its hunt to the same far point again and
  again). In a team match a
  sighting on or right beside an ally's building is aimed just off that building, on the army's side. A hunt ends like a wave (heavy losses, nobody busy for a while,
  a raid at home), and becomes a wave again on the first enemy building it finds. So a beaten side's last unit hiding in
  the woods is found, and AI-against-AI matches end (built in M5-4d, BUG-1068; hardened in M5-H5, BUG-1119 / BUG-1120;
  [03 Implementation (M5-4d)](03-technical-design.md#implementation-m5-4d)).
- A side that can no longer grow attacks with what it has: when it cannot pay for the unit it would train next (it waits
  for that one rather than buy a cheaper one; with no building free to train, for any unit of its army mix) and no income
  can close the gap (for a resource that unit lacks it knows no gold mine or forest it could send a worker to and has no
  worker on it, or it has no finished drop-off of its own and none being built, so nothing a worker gathers can ever come
  home: M6-S16, BUG-1935, docs/01's 2026-11-28 (d) row (2); a resource it can still gather does not help a unit that also
  lacks one it cannot), and it has at least
  `rules.json` `ai.starvedMinArmy` (1) combat units free, then after `ai.starvedWaveAfter` (60 s) in that state it sends
  every free combat unit in a wave whatever the wave threshold (or hunts, if it knows no enemy building), again after each
  wave's cooldown, at every difficulty; a raid on its base resets the clock, and 0 turns the rule off (built in M5-9a
  round 2, BUG-1153; [03 Implementation (M5-9a)](03-technical-design.md#implementation-m5-9a)). Waiting for that unit
  never stops the worker floor below: a starved side short of workers still trains them, since a worker is its only
  way back to the resource it lacks (M6-SH2, BUG-1534, the Producer's ruling; a floor since M6-S14).
- A side spends what it has (M6-S15, BUG-1890, docs/01's 2026-11-27-1857 row (4)): when the unit it would train next can
  never be paid for (the same test as above: short of a resource no income can bring, whatever its army's size and whether
  or not its base is raided), it trains instead the most wanted unit of its army mix it can pay for now, and with none of
  those any unit of its faction a free building of its own can train now, the worker included (one a think, as usual).
  Money it is saving for a build-order step or the Town Hall holds these buys only while it could ever fill that saving (a
  resource it knows where to gather and somewhere to deliver it); a side that still knows a mine or forest of the resource
  it lacks, and has a drop-off of its own (finished or being built) to bring it to, waits for its unit as before. One
  meaning of income for both rules and the savings (M6-S16): a mine its workers are sent to with nowhere to deliver is no
  income, and neither is a drop-off being built that three workers sent in turn never got to work on (its three tries spent
  with no progress; M6-SH4, BUG-1970, docs/01's 2026-11-29 (b) row (2)): a worker is still sent to it every few thinks.
- When its own gold is spent the AI expands to the far mines with a depot: short of gold for the unit it would train next,
  with no worker on gold and no gold mine it knows, it sends a worker to look at the start locations no player took, and
  once it has seen a free mine within `rules.json` `ai.farExpandReach` (384 m) of its Town Hall with no enemy drop-off by
  it (at one of those starts or anywhere else: the reach applies to every mine, a start location's included; BUG-1181), it
  builds its cheapest drop-off that costs no gold beside it (a Town Hall only if it can pay for one) and moves
  gatherers to it; one at a time, and 0 turns the rule off (built in M5-9b, BUG-1068;
  [03 Implementation (M5-9b)](03-technical-design.md#implementation-m5-9b)). It walks only to starts within that reach, and
  replaces a worker killed on the way only while it has lost at most `ai.scoutReplacements` (2) units in the match, as
  for its scout; past that it stops looking (M5-H6, BUG-1158 / BUG-1159).
- The AI rebuilds what it loses: a building its build order put up that is razed (or a site cancelled) is ordered again
  within a think or two, as a build order step due again, with the same reserve and site search as before; a House is
  rebuilt only when the population is within `rules.json` `ai.houseWhenPopWithin` (2) of its cap, the test it builds a
  new one by, and never at the hard cap (M5-H6, BUG-1116: a beaten side no longer rebuilds houses it doesn't need). With no Town Hall left and a worker alive, the Town Hall comes
  before every other step: on its old spot when that is free, else as near it as a site is, banking for it when it can't
  pay yet (army production spends only what is above its cost). If it cannot pay for the Town Hall yet and has no finished
  drop-off and none being built, it first builds its faction's cheapest drop-off it can pay for (the Depot, Supply Cache or
  Woodcutters' Lodge) by the nearest resource it knows, so its workers can deliver again while it saves for the hall
  (M6-S15, docs/01's 2026-11-27-1857 row (3)). A building site nobody works gets a worker sent to it, but after three
  such tries with no progress it is left alone (a site no worker can reach); a side with no finished drop-off never gives
  up on a drop-off site (a Town Hall or small drop-off being built): its last worker, even one waiting with its load beside
  the site, is sent to build it again (M6-S16, BUG-1934, docs/01's 2026-11-28 (d) row (4)). A lost expansion is not
  rebuilt yet (built in M5-4d
  slice 2; [03 Implementation (M5-4d slice 2)](03-technical-design.md#implementation-m5-4d-slice-2)). A side left with
  fewer workers (alive and in training) than `rules.json` `ai.minWorkers` (4) trains one a think at a finished building
  that trains workers, when it has the gold for one and, with any worker left, the population room (counting the workers
  already waiting in its queues, M6-SH3, BUG-1857, so it never pays for a worker that cannot start), whatever its build
  order says and even while its base is under attack; with no gold for one it sends nothing (M6-SH2, BUG-1465: a beaten
  side used to sit on its gold with a finished Town Hall for good; [03 Implementation (M6-SH2)](03-technical-design.md#implementation-m6-sh2);
  the floor since M6-S14, BUG-1660: a side cut down to one worker never trained another while it lived;
  [03 Implementation (M6-S14)](03-technical-design.md#implementation-m6-s14)).
- The AI parks its army at a rally point `rules.json` `ai.rallyDistance` (12 m) from its Town Hall toward the nearest
  enemy building it knows (toward the map's centre while it knows none). A point in or at the mouth of a one-cell passage
  (a lane one cell wide between cliffs, buildings or trees, as far as the AI knows them) moves to the nearest point on the
  same line within `ai.rallyReach` (6 m) that stands on open ground with no such lane that near, stepping back toward the
  Town Hall first and then out past the first point; with none it keeps the last such point it had (the first point if it
  never had one). So a parked army no longer stands in the one lane its own workers walk through to their mine (built in
  M6-S12, BUG-1461, Producer decision 2026-11-16; [03 Implementation (M6-S12)](03-technical-design.md#implementation-m6-s12)).
  The point it parks at is kept while it is still such a point and within `ai.rallyReach` of the first point, so an enemy
  building glimpsed one moment and gone the next no longer moves the army back and forth; a target elsewhere still moves
  it (M6-S14, BUG-1558; [03 Implementation (M6-S14)](03-technical-design.md#implementation-m6-s14)). The last such point
  is forgotten when the Town Hall it measures from changes (a hall lost, another building taken as its base), so the army
  never parks on the new hall's doorstep by a point laid for the old one (M6-SH3, Q7).
- The AI keeps about `rules.json` `ai.goldShare` (0.6) of its gatherers on gold, leaning toward what its build order is
  saving for. An idle worker goes to the known gold mine or forest nearest it. When no worker is idle and the split is off,
  one gatherer a think moves to the other resource, and it goes to the known node of that resource nearest the drop-off it
  delivers to (its nearest finished Town Hall, depot or camp), not the one nearest where it stands: a woodcutter at a far
  forest is no longer sent to an even farther mine beside it (built in M6-S12, BUG-1531, Producer decision 2026-11-16).
- The AI looks before it attacks uphill: a wave whose target stands on higher ground than the army goes first to the
  top of the ramp nearest the target, onto the target's own plateau, and on to the target once a member is there or the
  target is in its sight. On level ground, or against a target on the army's own level or below, nothing changes (built
  in M5-4d slice 2).
- The build order comes before the army once the army is wave-sized: when a due building, research or
  expansion step can't be paid yet, the AI keeps its cost in reserve (army production and the build order's later unit
  steps spend only what is above it; earlier steps, houses and the defense are unaffected) and moves its gatherers toward
  the resource the step lacks (`rules.json` `ai.reserveShift`: 0.25 more, or less, of the workers on gold). The reserve
  is kept only while the army, at home or out on a wave, is at least the opening's wave in both pop and cost
  (`ai.reserveArmyShare`, 1: the whole wave; since M7-6 an opening may set its own share, `attack.reserveArmyShare`, so
  one faction's opening can save for Age II earlier without changing its opponent's; the Teblor `standard` opening
  saves at 0.25 of its wave, since D31) and
  the base is not being defended: the first wave is always built before
  the AI saves, a wave that dies away has to be rebuilt before it saves again, and a raided base spends on its army.
  A resource the AI knows no node of is not held back, and a step short of one is not reserved at all (built in M5-4g,
  BUG-0981, BUG-1021, BUG-1023, BUG-1025; the "at home or out on a wave" wording is BUG-1026, Producer 2026-10-19;
  [03 Implementation (M5-4g)](03-technical-design.md#implementation-m5-4g)). Since M7-8 (Request 55, Producer decision
  2026-11-24) a step of an opening's build order may carry one of two switches, both off unless written: a unit step
  marked `throughReserve` spends through an earlier step's reserve (it is paid from the whole bank, as building and
  research steps are), and a building, research or expansion step marked `noReserve` is never saved for (the AI saves
  for the next step instead, if any) but is still bought the moment it can be paid. Army production outside the build
  order and the Town Hall rebuild keep the rule above unchanged. No shipped opening carries either switch yet
  ([03 Implementation (M7-8)](03-technical-design.md#implementation-m7-8)).
  **A side that has lost its soldier buildings saves for one** (M6-SH4, BUG-1933, docs/01's 2026-11-29 (b) row (1)): a
  side that has already sent at least one attack, still has a worker and has no building of its own, finished or being
  built, that trains a unit other than a worker (a summoned kind of unit is trained nowhere and does not count) saves for
  the first building step of its list, in the list's order, that is due, not done, not already sent, builds such a
  building, is not marked `noReserve`, and that only its price holds back, whatever the size of its army. That step is
  chosen before any other step is worked, so a step written earlier in the list waits for it too; while it is chosen,
  every other building step, the expansion step and the houses the AI builds on its own pay only from what the bank holds
  above its price (unit steps as under any reserve; a `throughReserve` unit step, research steps, the Town Hall rebuild
  that comes first, the small drop-off of a side with none and the far expansion are unaffected), and it is built at the
  first moment the bank can pay it. Before, a side with nine workers and no Barracks spent its wood a load at a time on
  houses, towers and an Armory and never held 150 wood, so the match never ended. A side razed to its workers before its
  first attack plays as before.
- The AI looks near home before it trusts what it sees far away: its scout sweeps until every waypoint is visited or the AI
  knows an enemy building and a forest and a gold mine within `rules.json` `ai.gatherReach` (64 m) of its Town Hall, and its
  gatherers go only to a node within that reach of one of its own finished drop-offs until home has been looked at: the
  scout's head ring (the eight points round the hall) seen, or the sweep ended with the scout alive. A forest or mine it
  knows only through an ally's eyes or a raider's far sighting counts as unknown until then; after, the nearest known node
  is taken wherever it is. So a start whose nearest forest lies past the reach gets its wood once the scout has circled home
  (its first minute or two out: measured 60-103 s after it leaves), not after the whole map. A scout that dies before the ring is seen is replaced by another worker
  and does not lift the reach; one that dies after it is replaced only if the AI still knows no node of some resource. Either
  way a scout is sent again only while the AI has lost at most `rules.json` `ai.scoutReplacements` (2) units in all, so a
  base whose scouts die at the door stops feeding workers to the role, and the reach then lifts as if home had been looked
  at (M6-SH1, BUG-1052 / 1053). The first scout's loss is always followed by one more (earlier losses in a fight are not the
  scout role's, BUG-1055), and a scout sent again stops looking, and gathers, as soon as the AI knows an enemy building, a
  gold mine and a forest anywhere that is not at an enemy's door: it stands at the far forest it found, so the first wood
  comes home a walk sooner (BUG-1056). A side whose scouting is over, that is short of a resource the next unit of its
  army mix needs and knows no gold mine or forest of it at all, sends a worker on the scout's sweep again, past the
  `ai.scoutReplacements` cap on its scout: a worker with nothing to gather if it has one, else one gathering the resource
  it does know; one at a time, at most one every `ai.scoutAfter` (15 s), walking only to ground it has never seen. It counts
  the workers it loses on these searches, and once it has lost `ai.scoutReplacements` (2) of them it sends no more, so an
  enemy camped at the door costs it at most that many workers (M6-S12, BUG-1460, Producer decision 2026-11-16; the gatherer
  and the count since M6-S14, BUG-1554 / 1556, Producer decision 2026-11-17). A seat with no finished drop-off may take any node. Built in M6-S5 (BUG-1045), the head ring
  and the replacement in M6-S7 (BUG-1047, BUG-1048; [03 Implementation (M6-S7)](03-technical-design.md#implementation-m6-s7);
  the fallback for a kind with no node in reach was built, measured and dropped: Producer decision, [01 change log](01-vision.md) 2026-11-05).
- Build orders, army compositions, and attack thresholds are per-faction data (`ai.json`), not code.
- Each faction's `ai.json` holds one to eight named openings (a build order, an army mix and attack thresholds each);
  at match start an Easy AI always plays the first, and a Normal or Hard AI picks one at random from the match seed, so
  two matches against the same faction can open differently while a replay or a save still reproduces the pick
  (built in M5-8a; since D21, 2026-10-18, each faction ships three, listed on its page under "AI build order (Normal)":
  the Malazans Combined arms, Crossbow push and Fast Age II, the Whirlwind Swarm, Raider rush and Holy war).
- An opening may give a difficulty its own build order (`buildOrders` in `ai.json`, beside the opening's `buildOrder`): a
  computer player of that difficulty follows its own list, every other difficulty the opening's `buildOrder`, and the
  army mix and attack thresholds stay the opening's for all of them. So one faction's Easy and Hard players can open
  differently where one order cannot serve both (built in M7-9, Request 59, for the Teblor, docs/01 2026-11-26 (3);
  [03 Implementation (M7-9)](03-technical-design.md#implementation-m7-9)). No shipped opening uses it yet.
- The AI adapts its army to what it has seen. It remembers, per unit slot, how many enemy combat units of that slot it saw
  at once (workers never count, nor an ally's units; only what its own fog-of-war view shows, a teammate's shared sight
  included), and that memory fades linearly to nothing over `rules.json` `ai.counterMemory` (180 s) unless a sighting at
  least as big renews it. When it picks the next unit to train, each unit of its opening's army mix weighs more by the
  share of the remembered enemy its slot counters (`ai.counters`, the template's "Countered by" column above: Line
  counters Shock and siege; Ranged counters casters; Shock counters Ranged, casters, siege and workers; casters and siege
  counter Line), times the difficulty's `counterStrength` (`ai.json`: Easy 0, so an Easy AI never adapts; Normal 0.5;
  Hard 1.0). A Hard AI that has seen only cavalry gives its Line twice the usual weight, a Normal one 1.5 times. No unit
  is weighted below its opening's mix and a unit the mix doesn't list is not added, so the shift tilts the army, it
  doesn't replace it (built in M5-9a, D14 c; [03 Implementation (M5-9a)](03-technical-design.md#implementation-m5-9a)).
  The shift shows only when the bank, not a saturated producer, limits what is trained: a single barracks that already
  trains the countering unit every time its queue empties cannot train more of it for a heavier weight (measured in D26a,
  BUG-1156; the pages' "How the AI adapts" say where that is the case for each faction).
  A summoned unit (`"slot": "summoned"`, the Wraith) is not counted: the memory stays seven slots wide (M8-6).
- The AI casts its abilities by simple rules (built in M5-4c; [03 Implementation (M5-4c)](03-technical-design.md#implementation-m5-4c)):
  a ground ability at a group of at least `rules.json` `ai.castMinTargets` (2) enemy units it sees within the ability's
  radius, a self aura or a summon with a radius when that many stand within the radius of the caster, and (M8-6) a summon
  that only makes units, which has no radius, when that many enemy units it sees stand within the caster's own sight. It
  never casts an ability whose `requires` it does not meet, nor (until its own rule) a teleport.
- The AI sees only its own fog-of-war view. It never reads hidden enemy state.

## Game flow

1. **Main menu:** Skirmish, Load Game, Settings, Quit. Load Game lists the saves and the recorded replays in one list
   (newest first: date, seed, players, length, and a Save / Replay tag; a save's length is the match time it was made at):
   Load resumes a save, Watch plays a replay back, Delete removes a file (a save with the recording beside it); a file that
   can't be read is listed for Delete, and a save that won't load says why (another version, other game data, damaged)
   (built in M6-V9; saves in M6-V14).
2. **Skirmish setup:** map, 2-4 player slots (each: human/AI, faction, difficulty, color, team), starting resources
   (standard / high), game speed. Default: free-for-all. Colours are unique per match: a slot can't pick a colour
   another slot holds. Single-player: slot 1 is always the local human, slots 2-4 are AI seats, each with its own
   difficulty (built in M6-V5: Add player / Remove player, 2-4 slots). A slot's team is 0 (no team: a side of its own,
   the free-for-all default) or 1-8; slots on one team are allies: they never attack each other, their friendly fire
   treats each other's units as their own, and the AI never targets an ally (the sim's half, M6-S4), and allies share
   vision (M6-S5, "Vision and fog of war"). The setup's **Team** list per slot offers None (the default) and Team 1-4,
   so a 2v2, a 1v1v2 or a 2v1 is set up from the menu; colours stay per slot, not per team. A match needs two sides:
   while every shown slot is on one team, Start is disabled with a line saying why (BUG-1062; such a match could never
   end) (built in M6-V16; the Load Game list marks each seat's team, "(T1)"). Built so far: the map seed and size, the
   slots, a **Game speed** list (Slow / Normal / Fast, default Normal) and the map generator's **Forests** and **Gold
   mines** counts (defaults 12 / 8; at least one forest and two gold mines per player, so every base keeps its start
   forest and start mines; at most 64 each) (M6-V15). The smallest map (128) fits only about 60 gold mines at the
   generator's spacing: asking for more places what fits, every base still with its start mines, and the match log says
   how many were placed (M6-VH4). **Starting resources** are a per-match preset, the same for every seat (`rules.json`
   `startingResources`, M6-S6): **Standard** 200 gold / 200 wood (the start every match had before presets, and the
   default) and **High** 1,000 gold / 1,000 wood; every seat starts with 5 workers either way (Producer default
   2026-11-05, owner may revisit; a "low" preset or per-slot presets are not planned). The save and the replay carry the
   preset (the older save and replay layouts read as Standard, though saves and recordings made before this change
   refuse to load anyway, since the game data changed with it). The setup's **Starting resources** list offers the
   presets by name, Standard picked by default, each one's description as its tooltip; Load Game names a save's or a
   replay's preset when it isn't Standard (built in M6-V17). The setup's **Map** list offers Generated (the default: the
   map generator on the seed, size and counts above) and then every hand-made map by name ("Map and terrain"), each
   one's description as its tooltip; picking one greys Map size, Forests and Gold mines, which show the map's own side
   and counts, and allows at most as many slots as the map has start locations, with a line saying so; Generated gives
   them back, and so does a map with more start locations (M6-VH5). The save and the replay carry the map, and Load Game
   names it (built in M6-V18). At High the AI plays its usual openings and spends the extra money as it goes: while it
   holds more than 200 gold + wood it starts its opening's timed steps (Age II, the later buildings) early, trains at
   every producer and leans its gatherers toward the kind it is short of, so it doesn't sit on the start (BUG-1050; at
   Standard it plays exactly as before).
3. **Match.** Pause any time (single-player). Game speeds: Slow 0.75×, Normal 1×, Fast 1.5×.
4. **Victory/defeat:** a player is out once they have **no unit left and no finished unit-producing building** (a
   hall that trains units: the Town Hall or one of the five unit halls; the Whirlwind's Holy Camp, Raider Camp and Archer
   Camp are such halls). Houses, the drop-off camp (Quartermaster's Depot / Supply Cache), the Forge, towers and
   unfinished sites don't need to fall. A summoned unit counts while it lives. A player that never had a building is never defeated
   (sandboxes). The last player or team standing wins: the match is over once every player still in is on one side (a
   team, or a player with no team) and at least two sides ever built (M6-S4). (Owner decision 2026-10-14; until then: no
   buildings left.) The end-of-match banner is about the local player's **side**: it reads Victory when the match is over
   and the local player's team still stands (even if the local player itself was knocked out earlier and its ally won),
   Defeat once the local player's whole side is out, and Draw when nobody stands or the match is drawn (below); the stats screen groups its rows by
   team, the players with no team last under their own "No team" label (Producer default 2026-10-27, M6-V16). A
   player that is out loses its remaining buildings on that tick: they collapse like razed ones (rubble, the ground opens,
   queued research and training go with them), and a collapse is **neither a kill nor a loss** in the stats, which count
   only what an enemy destroyed (Producer decisions 2026-10-14 and 2026-10-16, BUG-0703; built in M5-H2). Likewise a
   friendly-fire death (a unit killed by its own player's or an ally's splash, Cusser or other area effect) is a loss for
   its owner and **nobody's kill** (Producer decision 2026-10-27, BUG-1044; built in M6-S5).

   **A spent match ends in a draw** (owner decision 2026-11-25, design in docs/01's 2026-11-25-1437 row; built in M6-S13;
   "can still train" made exact in M6-SH3, docs/01's second 2026-11-27 row; the drop-off clause added in M6-S15). A match is *spent* when at least two sides that
   ever built are still in, and no player still in can still train a unit. A player can still train when a unit of theirs
   is being trained, or one is waiting in a production queue and there is population room for it now (a paid unit stuck at
   the population cap does not count by itself); or when they can produce (a finished unit-producing hall, or a worker) and
   can pay for at least one unit type of their faction, in gold **and** in wood, that is not at its unit limit. What they
   can pay with is their bank, plus, **only if they have a worker and a finished drop-off building of their own** (a site
   does not count, nor does an ally's), what their units are carrying and what is left of it on the map. A player with a
   worker and **no** finished drop-off of their own also counts what their units carry and what is left on the map **if
   their bank pays for one of their faction's drop-off buildings, and what is left of the bank after that price, plus the
   carried and map resources, pays for a unit** (they can build the drop-off and then mine; the drop-off's requirements
   are not asked: no shipped drop-off has any; M6-S15, BUG-1893, docs/01's 2026-11-27-1857 row (2)). A site, or the
   refund a cancel would give, still does not count. Population room is
   not asked here: a rich player at the population cap is not spent (they can build houses or lose units). A faction with a
   unit that costs nothing can always train. When a match has been
   spent for **5 game minutes** in a row (`rules.json` `draw.afterSeconds` 300), it ends in a **draw**: nobody is
   defeated by it, no building collapses, the match is simply over (and play goes on behind the result, as after a win).
   The 5 minutes start again from zero whenever a unit dies (a summoned unit's death or expiry does not count), whenever a
   player is knocked out, and whenever the match stops being spent (a cancelled order that refunds enough gold, say). So
   a side that is still finishing the others off with what it has is never cut short, while a stand-off in which nobody
   loses anything ends; a win on the same tick as the draw would fall is a win. A drawn match shows **Draw** on the
   end-of-match banner to a player whose side still stands, and **Defeat** to one whose whole side was knocked out before
   it; it never shows Victory, and no screen names a winner (M6-V29; the command-line `match` prints `result draw`). A
   draw is final: a side knocked out after it still reads Draw, live, in a watched replay and (for a two-sided match,
   M6-VH10) after loading a save made after that fall; with three or more sides a loaded save cannot yet tell a fall after
   the draw from one before it and reads Defeat (Request 60, the sim's next save-format change).
   While the 5 minutes run, a line at the top of the screen says so, from the first second: "No player can train new
   units. Draw in 5:00 unless a unit falls.", counting down; it starts again with the clock and goes when the clock stops
   or the match ends (in replays and loaded games too).
5. **Post-match stats:** resources gathered, units trained/lost/killed, buildings built/lost,
   army value over time (graph), time to Age II, and for each AI seat the opening it played ("Malazan Empire opened with
   Combined arms", the opening's description on hover; a human seat shows none; a watched replay shows the same line; built in
   M6-V13; the opening names are D21's, see [AI opponent](#ai-opponent)).
6. **Save/load** any time during a match (built in M6-V14): the pause menu's Save writes the match to a file (with the
   recording so far beside it) and says "Saved at m:ss" or why it couldn't; Load Game's Load resumes it at that moment,
   with the camera on the player's base (a save made before the first tick: its start location), nothing selected and
   the player colours in slot order. **A loaded match is not
   recorded** (a recording starts with the match at tick 0, so a resumed one has none): its pause menu says so, and Quit
   to menu writes no replay for it; the recording up to the save is the file beside the save. **A loaded match runs at
   Normal speed (1×)** whatever speed it was saved at: the save holds no game speed, and the setup's speed belongs to the
   match it started (M6-V15, BUG-1001). A save that won't load stays picked under its reason, so Delete removes that file
   (M6-V15, BUG-1000), scrolled into view (M6-VH4). A recording left in the save folder without its save is listed too,
   so Delete can remove it (M6-VH4). Saves are kept until the player deletes them. **Replays** are recorded for every match (built in M6-V9: every match started
   from the menu, kept until 20 newer ones push it out; watching one shows the match through player 1's fog, with the
   camera, minimap, selection and pause as in a match, the game speed of the match screen, and no orders).
7. **Settings:** resolution, window mode (windowed / borderless / fullscreen), VSync, graphics quality
   (Low / Medium / High presets), master/music/SFX volume, edge pan speed, confine cursor to window (on by default),
   keybinds.

## Resolved open items

All open items from the planning phase were decided by the owner on 2026-10-02. New open items
get added here with an **[OPEN]** tag until decided.

| Item | Decision | Where |
| --- | --- | --- |
| Number of resources | 2 (Gold, Wood) | [Economy](#economy) |
| High-ground vision advantage | **Yes**, StarCraft 2 style | [High ground](#high-ground) |
| Teblor ranged unit | Weak Javelin Thrower | [factions/teblor.md](factions/teblor.md) |
| Hero units | Not in v1 | [01-vision.md](01-vision.md#explicitly-out-of-scope-later-maybe) |
| Andii shock slot | Andii Rider (expensive, elite) | [factions/andii.md](factions/andii.md) |
