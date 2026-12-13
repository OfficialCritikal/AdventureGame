# Requirements Traceability Matrix (RTM)

Each requirement from the game design is traced to the code that implements it and the tests that prove it.

| ID  | Requirement | Implemented in | Proved by (tests in `GameTests.cs`) |
|-----|-------------|----------------|--------------------------------------|
| R01 | Rooms connect with reciprocal exits; invalid, duplicate or self connections are rejected | `Room.Connect`, `Room.GetReciprocalDirection` | `R01_Connect_*` (4 tests) |
| R02 | The player moves between rooms, remembers the way back, and is stopped by missing exits | `Player.TryMove`, `GoCommand` | `R02_TryMove_*` (3 tests) |
| R03 | The player takes, drops and carries the same item objects (case-insensitive names) | `Player.TryTake/TryDrop`, `Room.PlaceItem/RemoveItem`, `TakeCommand`, `DropCommand`, `InventoryCommand` | `R03_*` (4 tests) |
| R04 | Items behave differently when used (Item, Lamp) through one `TryUse` call | `Item.TryUse` (virtual), `Lamp.TryUse` (override), `UseCommand` | `R04_*` (4 tests) |
| R05 | A Potion heals a Wounded player and is consumed; it is refused when Healthy | `Potion.TryUse`, `Player.TryRecoverWithPotion` | `R05_*` (2 tests) |
| R06 | A locked door needs the exact key object; a door is never locked and open at once | `Door.TryOpen`, `Room.AttachDoor`, `OpenCommand` | `R06_*` (2 tests) |
| R07 | The Lever opens a new passage once and reports its state | `Lever.TryInteract`, `Lever.IsActivated`, `InteractCommand` | `R07_Lever_*` |
| R08 | The Goblin wounds then defeats the player and blocks its exit; the Weapon removes the Goblin | `Goblin.TryBlockPassage`, `Player.ReceiveGoblinAttack`, `Weapon.TryUse` | `R08_*` (3 tests) |
| R09 | The Chest needs its key, releases the same Treasure object, and carrying the Treasure wins | `TreasureChest.TryOpen`, `Program.Main` victory check | `R09_*` (2 tests) |
| R10 | Dark rooms are dangerous unless a lit Lamp is present | `Program.HasLight`, `Lamp.Toggle`, Grue check in `Program.Main` | `R10_HasLight_*` |
| R11 | `USE <item> [ON <target>]` is parsed correctly and bad grammar is rejected | `UseCommand.TryParseArguments` | `R11_UseCommand_*` (7 cases) |

## Not covered by automated tests
- Console output formatting (`ShowRoom`, `ShowInventory`) is checked by playing the game in the demo video.
- The Grue death and the full winning route are checked manually in the demo video.
