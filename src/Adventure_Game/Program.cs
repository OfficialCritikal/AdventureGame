#nullable enable
// =====================================================================
//  ADVENTURE GAME - the whole game in ONE file   (C#, .NET 8 or newer)
//
//  HOW TO RUN
//    1) dotnet new console -o AdventureGame
//    2) Replace AdventureGame/Program.cs with THIS file
//    3) cd AdventureGame
//    4) dotnet run
//
//  BLOCKS (scroll in this order while explaining):
//    1  Room            the map: exits, items, doors, creatures
//    2  Player          location, inventory, health
//    3  Items           Item -> Lamp, Potion, Weapon (inheritance)
//    4  World objects   Door, Lever, Goblin, TreasureChest (+ interfaces)
//    5  Commands        ICommand + one class per command (polymorphism)
//    6  Program         building the world, the game loop, the screen
// =====================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using static AdventureGame.ICommand;   // GO, LOOK, TAKE, DROP, INVENTORY, USE, OPEN, INTERACT
using static AdventureGame.Room;       // NORTH, SOUTH, EAST, WEST

namespace AdventureGame;


// =====================================================================
//  BLOCK 1 - ROOM  (the map)
//  OOP: class and objects | encapsulation (private setters) |
//       invariant (every exit works both ways) | one-to-many lists
// =====================================================================
public class Room
{
    public const string NORTH = "NORTH";
    public const string SOUTH = "SOUTH";
    public const string EAST = "EAST";
    public const string WEST = "WEST";

    // ---- Identity ------------------------------------------------------
    public string Name { get; }
    public string Description { get; set; }
    public bool IsLit { get; }                 // Archive is built with isLit: false

    public Room(string name, string description, bool isLit = true)
    {
        Name = name;
        Description = description;
        IsLit = isLit;
    }

    // ---- Exits: private setters, so ONLY Connect() can change them -------
    public Room? North { get; private set; }
    public Room? South { get; private set; }
    public Room? East { get; private set; }
    public Room? West { get; private set; }

    public Room? GetNeighbor(string direction) => direction switch
    {
        NORTH => North,
        SOUTH => South,
        EAST => East,
        WEST => West,
        _ => null
    };

    public static string GetReciprocalDirection(string direction) => direction switch
    {
        NORTH => SOUTH,
        SOUTH => NORTH,
        EAST => WEST,
        WEST => EAST,
        _ => throw new ArgumentException($"Use {NORTH}, {SOUTH}, {EAST}, or {WEST}.", nameof(direction))
    };

    // Check BOTH ends first, then write BOTH links, so a half-connection is impossible.
    public void Connect(string direction, Room room)
    {
        ArgumentNullException.ThrowIfNull(room);

        if (ReferenceEquals(this, room))
        {
            throw new InvalidOperationException("A room cannot be its own neighbor.");
        }

        string reciprocal = GetReciprocalDirection(direction);

        if (GetNeighbor(direction) is not null || room.GetNeighbor(reciprocal) is not null)
        {
            throw new InvalidOperationException("One or both rooms have a preexisting connection.");
        }

        SetNeighbor(direction, room);
        room.SetNeighbor(reciprocal, this);
    }

    private void SetNeighbor(string direction, Room neighbor)
    {
        switch (direction)
        {
            case NORTH: North = neighbor; break;
            case SOUTH: South = neighbor; break;
            case EAST: East = neighbor; break;
            case WEST: West = neighbor; break;
            default: throw new ArgumentException($"Use {NORTH}, {SOUTH}, {EAST}, or {WEST}.", nameof(direction));
        }
    }

    // ---- Contents: private lists + read-only views (encapsulation) -------
    private readonly List<Item> _items = new();
    private readonly List<IInteractable> _interactables = new();
    private readonly List<Goblin> _goblins = new();
    private readonly Dictionary<string, Door> _doors = new();

    public IReadOnlyList<Item> Items => _items.AsReadOnly();
    public IReadOnlyList<IInteractable> Interactables => _interactables.AsReadOnly();
    public IReadOnlyList<Goblin> Goblins => _goblins.AsReadOnly();
    public TreasureChest? Chest { get; private set; }

    // ---- Items (the SAME object moves between room and player) -----------
    public void PlaceItem(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (_items.Exists(current => ReferenceEquals(current, item)))
        {
            throw new InvalidOperationException("This room already contains the item.");
        }

        _items.Add(item);
    }

    public void RemoveItem(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);

        int index = _items.FindIndex(current => ReferenceEquals(current, item));

        if (index < 0)
        {
            throw new InvalidOperationException("This room does not contain the item.");
        }

        _items.RemoveAt(index);
    }

    public Item? FindItem(string itemName) =>
        _items.Find(item => string.Equals(item.Name, itemName, StringComparison.OrdinalIgnoreCase));

    // ---- Doors (ONE Door object is shared by both rooms of a passage) ----
    public Door? GetDoor(string direction) => _doors.TryGetValue(direction, out Door? door) ? door : null;

    public Door? FindDoor(string doorName) =>
        _doors.Values.FirstOrDefault(d => string.Equals(d.Name, doorName, StringComparison.OrdinalIgnoreCase));

    public void AttachDoor(string direction, Door door)
    {
        ArgumentNullException.ThrowIfNull(door);

        string opposite = GetReciprocalDirection(direction);
        Room? neighbor = GetNeighbor(direction);

        if (neighbor is null || !ReferenceEquals(neighbor.GetNeighbor(opposite), this))
        {
            throw new InvalidOperationException("Attach a door to an existing reciprocal passage.");
        }

        if (GetDoor(direction) is not null || neighbor.GetDoor(opposite) is not null)
        {
            throw new InvalidOperationException("This passage already has a door.");
        }

        _doors.Add(direction, door);
        neighbor._doors.Add(opposite, door);      // same object on both sides
    }

    // ---- Interactive mechanisms (the Lever) ------------------------------
    public void PlaceInteractable(IInteractable interactable)
    {
        ArgumentNullException.ThrowIfNull(interactable);

        if (string.IsNullOrWhiteSpace(interactable.Name))
        {
            throw new ArgumentException("An interactive object must have a name.", nameof(interactable));
        }

        if (FindInteractable(interactable.Name) is not null)
        {
            throw new InvalidOperationException("This room already contains an interactive object with that name.");
        }

        _interactables.Add(interactable);
    }

    public IInteractable? FindInteractable(string name) =>
        _interactables.Find(i => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase));

    // ---- Goblins (a Goblin guards ONE exit of the room that holds it) ----
    public void PlaceGoblin(Goblin goblin)
    {
        ArgumentNullException.ThrowIfNull(goblin);

        if (string.IsNullOrWhiteSpace(goblin.Name))
        {
            throw new ArgumentException("A Goblin must have a name.", nameof(goblin));
        }

        if (FindGoblin(goblin.Name) is not null)
        {
            throw new InvalidOperationException("A Goblin with that name already exists in this room.");
        }

        if (GetNeighbor(goblin.GuardedDirection) is null)
        {
            throw new InvalidOperationException("A Goblin must guard an existing exit.");
        }

        if (_goblins.Any(g => ReferenceEquals(g, goblin) || g.GuardedDirection == goblin.GuardedDirection))
        {
            throw new InvalidOperationException("This exit already has a Goblin guard.");
        }

        _goblins.Add(goblin);
    }

    public Goblin? FindGoblin(string name) =>
        _goblins.Find(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase));

    public Goblin? FindGuard(string direction) =>
        _goblins.Find(g => g.GuardedDirection == direction);

    public bool RemoveGoblin(Goblin goblin) => _goblins.Remove(goblin);

    // ---- Treasure Chest --------------------------------------------------
    public void PlaceChest(TreasureChest chest)
    {
        ArgumentNullException.ThrowIfNull(chest);

        if (Chest is not null)
        {
            throw new InvalidOperationException("This room already contains a Chest.");
        }

        Chest = chest;
    }

    // OPEN works on anything that is IOpenable: a Door OR the Chest.
    public IOpenable? FindOpenable(string name)
    {
        Door? door = FindDoor(name);

        if (door is not null)
        {
            return door;
        }

        if (Chest is not null && string.Equals(Chest.Name, name, StringComparison.OrdinalIgnoreCase))
        {
            return Chest;
        }

        return null;
    }
}


// =====================================================================
//  BLOCK 2 - PLAYER
//  OOP: encapsulation (the ONLY way to change location, inventory or
//       health is through these methods) | state transitions |
//       "validate first, change state second"
// =====================================================================
public enum PlayerHealth
{
    Healthy,
    Wounded,
    Defeated
}

public class Player
{
    private readonly List<Item> _inventory = new();

    public Room CurrentRoom { get; private set; }
    public string? ReturnDirection { get; private set; }      // the way back (safe from the Grue)
    public PlayerHealth Health { get; private set; } = PlayerHealth.Healthy;
    public bool IsDefeated => Health == PlayerHealth.Defeated;  // derived, not stored
    public IReadOnlyList<Item> Inventory => _inventory.AsReadOnly();

    public Player(Room startingRoom)
    {
        CurrentRoom = startingRoom ?? throw new ArgumentNullException(nameof(startingRoom));
    }

    // ---- Movement: every check happens BEFORE location changes -----------
    public bool TryMove(string direction, out string message, out bool fatalEncounter)
    {
        fatalEncounter = false;

        if (direction != NORTH && direction != SOUTH && direction != EAST && direction != WEST)
        {
            message = $"Unknown direction {direction}. Choose {NORTH}, {SOUTH}, {EAST}, or {WEST}.";
            return false;
        }

        Room? destination = CurrentRoom.GetNeighbor(direction);

        if (destination is null)
        {
            message = $"There is no exit {direction} from {CurrentRoom.Name}.";
            return false;
        }

        Door? door = CurrentRoom.GetDoor(direction);

        if (door is not null && !door.IsOpen)
        {
            message = $"The {door.Name} is closed. You cannot pass.";
            return false;
        }

        Goblin? guard = CurrentRoom.FindGuard(direction);

        if (guard is not null && guard.TryBlockPassage(this, direction, out message, out fatalEncounter))
        {
            return false;       // the Goblin stopped us: we did NOT move
        }

        ReturnDirection = GetReciprocalDirection(direction);
        CurrentRoom = destination;
        message = $"You move {direction} to {CurrentRoom.Name}.";
        return true;
    }

    // ---- Inventory: move the ORIGINAL item reference, never a copy -------
    public bool TryTake(string itemName, out string message)
    {
        Item? item = CurrentRoom.FindItem(itemName);

        if (item is null)
        {
            message = $"There is no {itemName} in {CurrentRoom.Name}.";
            return false;
        }

        CurrentRoom.RemoveItem(item);
        _inventory.Add(item);
        message = $"You take the {item.Name}.";
        return true;
    }

    public bool TryDrop(string itemName, out string message)
    {
        int index = _inventory.FindIndex(i => string.Equals(i.Name, itemName, StringComparison.OrdinalIgnoreCase));

        if (index < 0)
        {
            message = $"You are not carrying {itemName}.";
            return false;
        }

        Item item = _inventory[index];
        CurrentRoom.PlaceItem(item);
        _inventory.RemoveAt(index);
        message = $"You drop the {item.Name}.";
        return true;
    }

    public Item? FindItem(string itemName) =>
        _inventory.Find(i => string.Equals(i.Name, itemName, StringComparison.OrdinalIgnoreCase));

    public bool Carries(Item item) => _inventory.Any(carried => ReferenceEquals(carried, item));

    // ---- Health: Healthy -> Wounded -> Defeated --------------------------
    public void Defeat() => Health = PlayerHealth.Defeated;

    public PlayerHealth ReceiveGoblinAttack()
    {
        Health = Health == PlayerHealth.Healthy ? PlayerHealth.Wounded : PlayerHealth.Defeated;
        return Health;
    }

    // The Player checks EVERYTHING first, then changes health AND inventory together.
    public bool TryRecoverWithPotion(Potion potion, out string message)
    {
        ArgumentNullException.ThrowIfNull(potion);

        int index = _inventory.FindIndex(i => ReferenceEquals(i, potion));

        if (index < 0)
        {
            message = $"You must carry the {potion.Name} to use it.";
            return false;
        }

        if (Health != PlayerHealth.Wounded)
        {
            message = "You are already Healthy. The Potion is not needed.";
            return false;
        }

        _inventory.RemoveAt(index);          // the Potion is consumed
        Health = PlayerHealth.Healthy;
        message = "You drink the Potion and recover. You are Healthy.";
        return true;
    }
}


// =====================================================================
//  BLOCK 3 - ITEMS
//  OOP: inheritance (Lamp, Potion, Weapon ARE Items) | base(...) |
//       virtual method + override = polymorphism | encapsulated state
// =====================================================================
public class Item
{
    public string Name { get; }
    public string Description { get; }

    public Item(string name, string description)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Item name cannot be blank.", nameof(name));
        }

        Name = name;
        Description = description;
    }

    // Default: an ordinary Item (Old Coin, keys, Treasure) cannot be used.
    // Subclasses OVERRIDE this to give USE a different meaning.
    public virtual bool TryUse(Player player, string? target, out string message)
    {
        message = $"You cannot use the {Name}.";
        return false;
    }
}

public class Lamp : Item
{
    public bool IsOn { get; private set; }       // only Toggle() can flip it

    public Lamp(string name, string description) : base(name, description) { }

    public override bool TryUse(Player player, string? target, out string message)
    {
        if (target is not null)
        {
            message = "The Lamp does not accept a target.";
            return false;
        }

        message = Toggle(player);
        return true;
    }

    public string Toggle(Player player)
    {
        IsOn = !IsOn;

        if (IsOn)
        {
            return "The Lamp is now on.";
        }

        return Program.HasLight(player)
            ? "The Lamp is now off."
            : "The Lamp is now off." + Environment.NewLine + "The room falls dark.";
    }
}

public class Potion : Item
{
    public Potion(string name, string description) : base(name, description) { }

    public override bool TryUse(Player player, string? target, out string message)
    {
        ArgumentNullException.ThrowIfNull(player);

        if (target is not null)
        {
            message = "The Potion does not accept a target.";
            return false;
        }

        return player.TryRecoverWithPotion(this, out message);    // Player owns health + inventory
    }
}

public class Weapon : Item
{
    public Weapon(string name, string description) : base(name, description) { }

    public override bool TryUse(Player player, string? target, out string message)
    {
        ArgumentNullException.ThrowIfNull(player);

        if (string.IsNullOrWhiteSpace(target))
        {
            message = "Specify a Goblin: USE <weapon name> ON <goblin name>.";
            return false;
        }

        Goblin? goblin = player.CurrentRoom.FindGoblin(target);

        if (goblin is not null && player.CurrentRoom.RemoveGoblin(goblin))   // Room owns the removal
        {
            message = $"You strike the {goblin.Name} with the {Name}. The {goblin.Name} is defeated.";
            return true;
        }

        message = "There is no matching Goblin here. Nothing happens.";
        return false;
    }
}


// =====================================================================
//  BLOCK 4 - WORLD OBJECTS  (not collectible)
//  OOP: interfaces (IOpenable, IInteractable) | object collaboration |
//       invariant (a Door is never locked AND open) |
//       derived state (Lever.IsActivated reads the real map)
// =====================================================================
public interface IOpenable
{
    string Name { get; }
    bool TryOpen(Player player, out string message);
}

public interface IInteractable
{
    string Name { get; }
    string Status { get; }
    bool TryInteract(out string message);
}

public class Door : IOpenable
{
    private readonly Item? _requiredKey;

    public string Name { get; }
    public bool IsLocked { get; private set; }
    public bool IsOpen { get; private set; }

    public Door(string name, Item? requiredKey = null)
    {
        Name = name;
        _requiredKey = requiredKey;
        IsLocked = requiredKey is not null;
    }

    public bool TryOpen(Player player, out string message)
    {
        if (IsOpen)
        {
            message = $"The {Name} is already open.";
            return false;
        }

        if (IsLocked)
        {
            // Object IDENTITY: it must be the exact key, not just one with the same name.
            bool carriesKey = _requiredKey is not null && player.Carries(_requiredKey);

            if (!carriesKey)
            {
                message = $"The {Name} is locked. You need its key.";
                return false;
            }

            IsLocked = false;
            IsOpen = true;
            message = $"You unlock and open the {Name}.";
            return true;
        }

        IsOpen = true;
        message = $"You open the {Name}.";
        return true;
    }
}

public class Lever : IInteractable
{
    public string Name { get; }
    public Room Source { get; }
    public Room Destination { get; }
    public string Direction { get; }

    // Derived state: no flag to keep in sync, we just ask the real map.
    public bool IsActivated => ReferenceEquals(Source.GetNeighbor(Direction), Destination);
    public string Status => IsActivated ? "activated" : "inactive";

    public Lever(string name, Room source, Room destination, string direction)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);

        if (direction != NORTH && direction != SOUTH && direction != EAST && direction != WEST)
        {
            throw new ArgumentException("Use a cardinal direction.", nameof(direction));
        }

        if (ReferenceEquals(source, destination))
        {
            throw new InvalidOperationException("A Lever cannot connect a room to itself.");
        }

        Name = name;
        Source = source;
        Destination = destination;
        Direction = direction;
    }

    public bool TryInteract(out string message)
    {
        if (IsActivated)
        {
            message = $"The {Name} has already opened the passage.";
            return false;
        }

        Source.Connect(Direction, Destination);    // the Lever ASKS Room; it never edits exits itself
        message = $"You pull the {Name}. A new passage opens to the {Direction}.";
        return true;
    }
}

public class Goblin
{
    public string Name { get; }
    public string GuardedDirection { get; }

    public Goblin(string name, string guardedDirection)
    {
        if (guardedDirection != NORTH && guardedDirection != SOUTH &&
            guardedDirection != EAST && guardedDirection != WEST)
        {
            throw new ArgumentException("Use a cardinal direction.", nameof(guardedDirection));
        }

        Name = name;
        GuardedDirection = guardedDirection;
    }

    // Only reacts to the ONE guarded exit, and only if this Goblin is really placed in the room.
    public bool TryBlockPassage(Player player, string direction, out string message, out bool fatalEncounter)
    {
        fatalEncounter = false;
        ArgumentNullException.ThrowIfNull(player);

        if (direction != GuardedDirection || !ReferenceEquals(player.CurrentRoom.FindGuard(direction), this))
        {
            message = string.Empty;
            return false;
        }

        PlayerHealth outcome = player.ReceiveGoblinAttack();   // Goblin ASKS Player to change health
        fatalEncounter = outcome == PlayerHealth.Defeated;
        message = fatalEncounter
            ? $"The {Name} attacks again. You have been defeated."
            : $"The {Name} blocks your path and strikes you. You are Wounded.";
        return true;
    }
}

public class TreasureChest : IOpenable
{
    private readonly Item _requiredKey;
    private Item? _containedTreasure;

    public string Name { get; }
    public bool IsLocked { get; private set; }
    public bool IsOpen { get; private set; }
    public Item? ContainedTreasure => _containedTreasure;

    public TreasureChest(string name, Item requiredKey, Item treasure)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(requiredKey);
        ArgumentNullException.ThrowIfNull(treasure);

        Name = name;
        _requiredKey = requiredKey;
        _containedTreasure = treasure;
        IsLocked = true;
    }

    public bool TryOpen(Player player, out string message)
    {
        ArgumentNullException.ThrowIfNull(player);

        if (IsOpen)
        {
            message = $"The {Name} is already open.";
            return false;
        }

        if (IsLocked && !player.Carries(_requiredKey))
        {
            message = $"The {Name} is locked. You need its key.";
            return false;
        }

        if (_containedTreasure is null)
        {
            message = $"The {Name} has nothing to release.";
            return false;
        }

        player.CurrentRoom.PlaceItem(_containedTreasure);   // the SAME Treasure object moves to the room
        _containedTreasure = null;
        IsLocked = false;
        IsOpen = true;
        message = $"You unlock and open the {Name}. The Treasure is now in {player.CurrentRoom.Name}.";
        return true;
    }
}


// =====================================================================
//  BLOCK 5 - COMMANDS
//  OOP: interface (ICommand) | polymorphism: Program calls
//       selected.Execute(...) once and each command runs its own code |
//       each command only checks grammar; the game rules stay in
//       Player / Room / Door / etc.
// =====================================================================
public interface ICommand
{
    public const string LOOK = "LOOK";
    public const string GO = "GO";
    public const string TAKE = "TAKE";
    public const string DROP = "DROP";
    public const string INVENTORY = "INVENTORY";
    public const string USE = "USE";
    public const string OPEN = "OPEN";
    public const string INTERACT = "INTERACT";

    string Verb { get; }                                              // which word triggers it
    bool HasValidArguments(string[] words, out string message);       // grammar only
    void Execute(Player player, string target);                       // the normal effect
    string DescribeInterruptedAttempt();                              // Grue narration
}

public class GoCommand : ICommand
{
    public string Verb => ICommand.GO;

    public bool HasValidArguments(string[] words, out string message)
    {
        message = words.Length == 2 ? string.Empty : $"Use {Verb} followed by one direction.";
        return words.Length == 2;
    }

    public void Execute(Player player, string target)
    {
        bool moved = player.TryMove(target, out string message, out bool fatalEncounter);
        Console.WriteLine(message);

        if (moved)
        {
            Program.ShowRoom(player);
        }
        else if (!fatalEncounter)
        {
            Console.WriteLine($"You remain in {player.CurrentRoom.Name}.");
        }
    }

    public string DescribeInterruptedAttempt() =>
        "You rush blindly ahead and stumble upon an angry woken-up beast.";
}

public class LookCommand : ICommand
{
    public string Verb => ICommand.LOOK;

    public bool HasValidArguments(string[] words, out string message)
    {
        message = words.Length == 1 ? string.Empty : $"{Verb} takes no arguments.";
        return words.Length == 1;
    }

    public void Execute(Player player, string target) => Program.ShowRoom(player);

    public string DescribeInterruptedAttempt() =>
        "As you look into the darkness, the darkness stares back at you.";
}

public class TakeCommand : ICommand
{
    public string Verb => ICommand.TAKE;

    public bool HasValidArguments(string[] words, out string message)
    {
        message = words.Length >= 2 ? string.Empty : $"Use {Verb} followed by an item name.";
        return words.Length >= 2;
    }

    public void Execute(Player player, string target)
    {
        player.TryTake(target, out string message);
        Console.WriteLine(message);
    }

    public string DescribeInterruptedAttempt() =>
        "You reach into the blackness. Something reaches back.";
}

public class DropCommand : ICommand
{
    public string Verb => ICommand.DROP;

    public bool HasValidArguments(string[] words, out string message)
    {
        message = words.Length >= 2 ? string.Empty : $"Use {Verb} followed by an item name.";
        return words.Length >= 2;
    }

    public void Execute(Player player, string target)
    {
        player.TryDrop(target, out string message);
        Console.WriteLine(message);
    }

    public string DescribeInterruptedAttempt() =>
        "You drop one of your belongings. The sound it makes echoes and serves as a beacon for the thing that lurks in the darkness.";
}

public class InventoryCommand : ICommand
{
    public string Verb => ICommand.INVENTORY;

    public bool HasValidArguments(string[] words, out string message)
    {
        message = words.Length == 1 ? string.Empty : $"{Verb} takes no arguments.";
        return words.Length == 1;
    }

    public void Execute(Player player, string target) => Program.ShowInventory(player);

    public string DescribeInterruptedAttempt() =>
        "You rummage through your belongings looking for something, but something else finds you first.";
}

// USE <item> [ON <target>]  - the command only PICKS the item; the item decides what happens.
public class UseCommand : ICommand
{
    public string Verb => ICommand.USE;

    public static bool TryParseArguments(string arguments, out string itemName, out string? targetName)
    {
        string[] words = arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int separator = Array.FindIndex(words, w => w.Equals("ON", StringComparison.OrdinalIgnoreCase));
        itemName = string.Empty;
        targetName = null;

        if (words.Length == 0)
        {
            return false;
        }

        if (separator == -1)
        {
            itemName = string.Join(" ", words);
            return true;
        }

        if (separator == 0 || separator == words.Length - 1 ||
            Array.FindIndex(words, separator + 1, w => w.Equals("ON", StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            return false;
        }

        itemName = string.Join(" ", words, 0, separator);
        targetName = string.Join(" ", words, separator + 1, words.Length - separator - 1);
        return true;
    }

    public bool HasValidArguments(string[] words, out string message)
    {
        bool valid = TryParseArguments(string.Join(" ", words, 1, words.Length - 1), out _, out _);
        message = valid ? string.Empty : "Use USE <object> [ON <target>].";
        return valid;
    }

    public void Execute(Player player, string target)
    {
        if (!TryParseArguments(target, out string itemName, out string? targetName))
        {
            Console.WriteLine("Use USE <object> [ON <target>].");
            return;
        }

        Item? selectedItem = player.FindItem(itemName);

        if (selectedItem is null)
        {
            Console.WriteLine($"You are not carrying {itemName}.");
            return;
        }

        // POLYMORPHISM: the variable is an Item, but the real object (Lamp, Potion,
        // Weapon or plain Item) decides which TryUse runs.
        selectedItem.TryUse(player, targetName, out string message);
        Console.WriteLine(message);
    }

    public string DescribeInterruptedAttempt() =>
        "A heavy movement in the darkness interrupts your thoughts.";
}

public class OpenCommand : ICommand
{
    public string Verb => ICommand.OPEN;

    public bool HasValidArguments(string[] words, out string message)
    {
        message = words.Length >= 2 ? string.Empty : $"Use {Verb} followed by an object name.";
        return words.Length >= 2;
    }

    public void Execute(Player player, string target)
    {
        IOpenable? openable = player.CurrentRoom.FindOpenable(target);   // a Door OR the Chest

        if (openable is null)
        {
            Console.WriteLine($"There is no {target} to open in {player.CurrentRoom.Name}.");
            return;
        }

        openable.TryOpen(player, out string message);
        Console.WriteLine(message);
    }

    public string DescribeInterruptedAttempt() =>
        "You reach for something in the darkness. Something reaches you first.";
}

public class InteractCommand : ICommand
{
    public string Verb => ICommand.INTERACT;

    public bool HasValidArguments(string[] words, out string message)
    {
        message = words.Length >= 2 ? string.Empty : $"Use {Verb} followed by an object name.";
        return words.Length >= 2;
    }

    public void Execute(Player player, string target)
    {
        IInteractable? interactable = player.CurrentRoom.FindInteractable(target);

        if (interactable is null)
        {
            Console.WriteLine($"You cannot interact with {target} here.");
            return;
        }

        interactable.TryInteract(out string message);
        Console.WriteLine(message);
    }

    public string DescribeInterruptedAttempt() =>
        "You reach toward something in the dark. A sudden movement interrupts you.";
}


// =====================================================================
//  BLOCK 6 - PROGRAM  (entry point)
//  Order of every typed command:
//    read -> QUIT? -> find command -> check grammar -> GRUE CHECK ->
//    Execute -> defeated? -> won?
//  OOP: Program coordinates; it never edits a room or a player directly.
// =====================================================================
public class Program
{
    public const string QUIT = "QUIT";

    private static readonly string HelpList =
        $"{GO} <direction>, {LOOK}, {TAKE} <item name>, {DROP} <item name>, " +
        $"{USE} <item name>, {OPEN} <object name>, {INTERACT} <object name>, {INVENTORY}";

    public static void Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        // ---- 6a. BUILD THE WORLD: rooms are objects, Connect() links both ways ----
        Room entrance = new Room("Entrance", "A dry stone chamber with daylight spilling through the doorway.");
        Room gallery = new Room("Gallery", "A long gallery lined with faded banners.");
        Room archive = new Room("Archive", "An archive whose shelves hold dust-covered chronicles.", false);   // DARK
        Room storage = new Room("Storage", "A small storeroom with stacked wooden crates.");
        Room workshop = new Room("Workshop", "A quiet workshop lined with tools and benches.");
        Room innerHall = new Room("Inner Hall", "A quiet hall behind the workshop.");

        entrance.Connect(EAST, gallery);
        gallery.Connect(NORTH, archive);
        gallery.Connect(EAST, storage);
        workshop.Connect(EAST, innerHall);          // Storage -> Workshop is added later by the Lever

        // ---- 6b. CREATE ONE OBJECT OF EACH ITEM AND PLACE IT -----------------------
        Item oldCoin = new Item("Old Coin", "A tarnished coin stamped with a forgotten crest.");
        Item copperRing = new Item("Copper Ring", "A small ring with a dull copper finish.");
        Item brassToken = new Item("Brass Token", "A square brass token etched with a small tower.");
        Lamp lamp = new Lamp("Lamp", "A sturdy oil lamp with a metal switch.");
        Item ironKey = new Item("Iron Key", "A cold iron key with a square bow.");
        Weapon weapon = new Weapon("Weapon", "A balanced sword suited to fighting a Goblin.");
        Potion potion = new Potion("Potion", "A small vial of restorative medicine.");
        Item chestKey = new Item("Chest Key", "A small brass key with a carved handle.");
        Item treasure = new Item("Treasure", "An ornate golden relic worth the journey.");   // the goal

        gallery.PlaceItem(oldCoin);
        gallery.PlaceItem(copperRing);
        gallery.PlaceItem(lamp);
        archive.PlaceItem(brassToken);
        archive.PlaceItem(ironKey);
        storage.PlaceItem(weapon);
        workshop.PlaceItem(potion);
        innerHall.PlaceItem(chestKey);              // the Treasure starts INSIDE the chest, not in the room

        // ---- 6c. WORLD OBJECTS: door, lever, goblin, chest -------------------------
        Door ironDoor = new Door("Iron Door", ironKey);                         // locked; needs THIS key
        gallery.AttachDoor(EAST, ironDoor);                                     // Gallery <-> Storage

        Lever lever = new Lever("Lever", storage, workshop, NORTH);             // will connect Storage -> Workshop
        storage.PlaceInteractable(lever);

        Goblin goblin = new Goblin("Goblin", EAST);                             // guards Workshop -> Inner Hall
        workshop.PlaceGoblin(goblin);

        TreasureChest chest = new TreasureChest("Treasure Chest", chestKey, treasure);
        innerHall.PlaceChest(chest);

        // ---- 6d. PLAYER + COMMAND LIST (all stored as ICommand references) ---------
        Player player = new Player(entrance);

        IReadOnlyList<ICommand> commands = new ICommand[]
        {
            new GoCommand(), new LookCommand(), new TakeCommand(), new DropCommand(),
            new InventoryCommand(), new UseCommand(), new OpenCommand(), new InteractCommand()
        };

        Console.WriteLine("Adventure Game — Treasure and Victory");
        Console.WriteLine($"Commands: {HelpList}, {QUIT}.");
        ShowRoom(player);

        // ---- 6e. THE GAME LOOP -----------------------------------------------------
        while (true)
        {
            Console.Write("> ");
            string normalized = NormalizeInput(Console.ReadLine());

            if (normalized.Length == 0)
            {
                Console.WriteLine($"Enter {HelpList}, or {QUIT}.");
                continue;
            }

            string[] words = normalized.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            string verb = words[0];
            string target = words.Length > 1 ? string.Join(" ", words, 1, words.Length - 1) : "";

            // Step 1: QUIT belongs to Program (it controls the session, not the world)
            if (verb == QUIT)
            {
                if (words.Length != 1)
                {
                    Console.WriteLine($"{QUIT} takes no arguments.");
                    continue;
                }

                Console.WriteLine("You leave the dungeon.");
                break;
            }

            // Step 2: find the command object, then let IT check its own grammar
            ICommand? selected = FindCommand(verb, commands);

            if (selected is null)
            {
                Console.WriteLine($"Unknown command. Use {HelpList}, or {QUIT}.");
                continue;
            }

            if (!selected.HasValidArguments(words, out string syntaxMessage))
            {
                Console.WriteLine(syntaxMessage);
                continue;
            }

            // Step 3: THE GRUE. Checked BEFORE the command runs, even if the command would fail.
            // Safe in the dark: going back the way you came, or switching a carried, OFF lamp on.
            bool interrupted = false;

            if (!HasLight(player))
            {
                bool safeRetreat = verb == GO && target == player.ReturnDirection;
                bool safeLampReactivation = verb == USE &&
                    UseCommand.TryParseArguments(target, out string itemName, out string? targetName) &&
                    targetName is null && player.FindItem(itemName) is Lamp offLamp && !offLamp.IsOn;

                if (!safeRetreat && !safeLampReactivation)
                {
                    Console.WriteLine(selected.DescribeInterruptedAttempt());   // narration comes from the command
                    Console.WriteLine("A Grue devours you. You have been defeated.");
                    player.Defeat();
                    interrupted = true;
                }
            }

            // Step 4: the normal effect: ONE call, many different behaviours (polymorphism)
            if (!interrupted)
            {
                selected.Execute(player, target);
            }

            // Step 5: end conditions. Defeat first, then Victory.
            if (player.IsDefeated)
            {
                break;
            }

            if (player.Carries(treasure))            // the exact Treasure object, not just a name
            {
                Console.WriteLine("You recovered the Treasure. Victory!");
                break;
            }
        }
    }

    private static ICommand? FindCommand(string verb, IReadOnlyList<ICommand> commands) =>
        commands.FirstOrDefault(c => c.Verb == verb);

    public static string NormalizeInput(string? input) =>
        input?.Trim().ToUpperInvariant() ?? QUIT;       // end of input counts as QUIT

    // ---- 6f. LIGHT: derived from the room + any lit Lamp carried or lying in the room ----
    public static bool HasLight(Player player)
    {
        Room room = player.CurrentRoom;
        return room.IsLit ||
            player.Inventory.OfType<Lamp>().Any(l => l.IsOn) ||
            room.Items.OfType<Lamp>().Any(l => l.IsOn);
    }

    // ---- 6g. SCREEN OUTPUT ----------------------------------------------------------------
    public static void ShowRoom(Player player)
    {
        if (!HasLight(player))
        {
            Console.WriteLine("It is dark. You cannot see the room or its contents.");
            return;
        }

        Room room = player.CurrentRoom;
        Console.WriteLine($"{room.Name}: {room.Description}");
        Console.WriteLine($"  {NORTH}: {room.North?.Name ?? "(none)"}");
        Console.WriteLine($"  {SOUTH}: {room.South?.Name ?? "(none)"}");
        Console.WriteLine($"   {EAST}: {room.East?.Name ?? "(none)"}");
        Console.WriteLine($"   {WEST}: {room.West?.Name ?? "(none)"}");

        Console.WriteLine(room.Items.Count == 0
            ? "  Items: (none)"
            : $"  Items: {string.Join(", ", room.Items.Select(item => item.Name))}");

        foreach (string direction in new[] { NORTH, SOUTH, EAST, WEST })
        {
            Door? door = room.GetDoor(direction);

            if (door is not null)
            {
                string state = door.IsOpen ? "open" : door.IsLocked ? "locked" : "closed";
                Console.WriteLine($"  {direction} door: {door.Name} ({state})");
            }
        }

        foreach (IInteractable interactable in room.Interactables)
        {
            Console.WriteLine($"  Mechanism: {interactable.Name} ({interactable.Status})");
        }

        foreach (Goblin creature in room.Goblins)
        {
            Console.WriteLine($"  Creature: {creature.Name}");
        }

        if (room.Chest is TreasureChest container)
        {
            string state = container.IsOpen ? "open" : container.IsLocked ? "locked" : "closed";
            Console.WriteLine($"  Container: {container.Name} ({state})");
        }
    }

    public static void ShowInventory(Player player)
    {
        if (player.Inventory.Count == 0)
        {
            Console.WriteLine("Inventory: (empty)");
            return;
        }

        Console.WriteLine("Inventory:");

        foreach (Item item in player.Inventory)
        {
            Console.WriteLine($"  - {item.Name}: {item.Description}");
        }
    }
}
