# ATrueRPG - Unity

A turn-based RPG dungeon crawler built in Unity with procedurally generated dungeons, a full combat system, status effects, inventory management, equipment, and persistent save data.

---

## 📋 Table of Contents

- [Features](#features)
- [Project Structure](#project-structure)
- [Getting Started](#getting-started)
- [Systems Overview](#systems-overview)
- [Configuration](#configuration)
- [Requirements](#requirements)

---

## Features

- **Procedural dungeon generation** - BSP (Binary Space Partitioning) tree splits the map into rooms connected by L-shaped corridors, producing a unique layout every run
- **Turn-based combat** - Speed-sorted initiative order; player and enemies each take structured turns via a coroutine-driven loop
- **Combat mechanics** - Attack resolution with defense mitigation, critical hits, and knockback
- **Status effects** - Poison, Burning (tick damage), Stun (skip turn), and Shield, all with duration tracking
- **Enemy AI types** - Aggressive (always attacks), Defensive (heals when low HP), and Random (mixed)
- **XP & levelling** - Defeat enemies to gain XP; level-ups scale HP, attack, defense, and speed
- **Inventory system** - Stackable items, equippable weapons/armour/accessories with stat modifiers, and consumable health potions
- **ScriptableObject items & skills** - Data-driven design; create new items and skills entirely in the Unity Inspector
- **Persistent save system** - JSON serialisation of player stats, inventory, equipped items, dungeon level, seed, and world position
- **HUD** - Live HP slider, XP bar, level label, scrolling combat log, and panels for Game Over and Inventory

---

## Project Structure

```
main/
├── 
│  ├── DungeonGenerator.cs   # BSP dungeon generation, tilemap painting, entity spawning
│  ├── RPGCombat.cs          # CombatStats, HitResult, status effects, RPGPlayer, RPGEnemy, SkillData
│  ├── TurnManager.cs        # Initiative queue, turn loop coroutine, ICombatant interface
│  ├── Inventory.cs          # ItemData (ScriptableObject), InventorySlot, Inventory singleton
│  └── RPGSaveAndUI.cs       # SaveSystem (JSON), RPGDungeonUI (HUD + action buttons)
```

---

## Getting Started

1. **Clone the repository**
   ```bash
   git clone https://github.com/StargazingElectrified/ATrueRPG.git
   ```
2. Open the project in **Unity 2022.3 LTS** or newer.
3. Open your starting scene from `Assets/Scenes/`.
4. Assign the required Tilemaps and tile assets to `DungeonGenerator` in the Inspector.
5. Create `ItemData` and `SkillData` assets via **Assets > Create > RPG > Item / Skill**.
6. Hit **Play** - a new dungeon is generated automatically on `Start`.

---

## Systems Overview

### Dungeon Generation (`DungeonGenerator.cs`)

The generator uses a recursive **Binary Space Partition** tree:

```
Root partition
├── Left child  → carved room + corridors
└── Right child → carved room + corridors
         └── ... (recursive until leaves are too small)
```

After carving, rooms are connected by tracing an L-shaped corridor between each sibling pair. Tiles are then painted onto two Unity Tilemaps (floor and wall). Entities are spawned last: player in room 0, exit in the final room, and enemies scattered through all intermediate rooms.

### Turn-Based Combat (`TurnManager.cs` + `RPGCombat.cs`)

Combatants register with `TurnManager` on `Start`. When combat begins, the initiative list is sorted by `Speed` (descending). The turn loop runs as a coroutine:

| Actor | Behaviour |
|---|---|
| **Player** | Pauses the loop with `WaitUntil`; resumes when `EndPlayerTurn()` is called from a UI button |
| **Enemy** | Runs `TakeTurnAsync()` - ticks statuses, checks for Stun, then executes AI logic |

**Damage formula:** `max(1, attacker.attack - defender.defense)`, multiplied by `critMultiplier` on a crit.

### Status Effects

| Effect | Behaviour |
|---|---|
| Poisoned / Burning | Deals `tickDamage` per turn for N turns |
| Stunned | Skips the affected combatant's turn |
| Shielded | Tracked but effect applied by skill/item logic |

Statuses are refreshed (not stacked) if reapplied before they expire.

### Inventory & Equipment (`Inventory.cs`)

- Items are `ScriptableObject` assets - drag them into the Inspector, no code changes needed.
- Stackable items fill existing slots first, then open slots.
- Equipping an item unequips the previous item in that slot, refunds it to the bag, and applies the stat delta to the player.

### Save System (`RPGSaveAndUI.cs` - `SaveSystem`)

Data is serialised to JSON at `Application.persistentDataPath/dungeon_save.json`. The save captures:

- Player level, XP, and all stats
- Full inventory (item names + quantities) and equipped item names
- Dungeon floor number, random seed, and player world position

---

## Configuration

All tunable values are `[SerializeField]` fields visible in the Unity Inspector.

**`DungeonGenerator` key fields**

| Field | Default | Description |
|---|---|---|
| `dungeonWidth / Height` | 80 × 60 | Total grid size in tiles |
| `minLeafSize` | 10 | Smallest partition before splitting stops |
| `minRoomSize` | 5 | Smallest carved room dimension |
| `enemiesPerRoom` | 2 | Enemies spawned in each non-start/non-exit room |

**`CombatStats` defaults (per prefab)**

| Stat | Player | Description |
|---|---|---|
| `maxHp` | 30 | Starting hit points |
| `attack` | 8 | Base damage before defense mitigation |
| `defense` | 3 | Damage reduction per hit |
| `speed` | 5 | Determines initiative order |
| `critChance` | 10% | Probability of a critical hit |

---

## Requirements

- **Unity** 2022.3 LTS or newer
- **TextMeshPro** (included in Unity via Package Manager)
- **2D Tilemap** package (built-in)
- No third-party dependencies

---

## 📄 License

This project is released under the [MIT License](LICENSE).
