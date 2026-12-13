using AdventureGame;
using Xunit;

namespace Adventure_Game.Tests;

// =====================================================================
//  Unit tests for the Adventure Game.  Each test name starts with the
//  RTM id it proves (see RTM.MD).
// =====================================================================
public class GameTests
{
    // ---- helpers ------------------------------------------------------
    private static (Room a, Room b) TwoRoomsEast()
    {
        Room a = new("A", "Room A");
        Room b = new("B", "Room B");
        a.Connect(Room.EAST, b);
        return (a, b);
    }

    private static Player PlayerCarrying(Room room, Item item)
    {
        room.PlaceItem(item);
        Player player = new(room);
        Assert.True(player.TryTake(item.Name, out _));
        return player;
    }

    // ===================== ROOMS AND MOVEMENT ==========================
    [Fact]
    public void R01_Connect_CreatesReciprocalExits()
    {
        (Room a, Room b) = TwoRoomsEast();
        Assert.Same(b, a.East);
        Assert.Same(a, b.West);
    }

    [Fact]
    public void R01_Connect_SameRoom_Throws()
    {
        Room a = new("A", "Room A");
        Assert.Throws<InvalidOperationException>(() => a.Connect(Room.NORTH, a));
    }

    [Fact]
    public void R01_Connect_ExistingConnection_Throws()
    {
        (Room a, _) = TwoRoomsEast();
        Room c = new("C", "Room C");
        Assert.Throws<InvalidOperationException>(() => a.Connect(Room.EAST, c));
    }

    [Fact]
    public void R01_Connect_InvalidDirection_Throws()
    {
        Room a = new("A", "Room A");
        Room b = new("B", "Room B");
        Assert.Throws<ArgumentException>(() => a.Connect("UP", b));
    }

    [Fact]
    public void R02_TryMove_Succeeds_AndRemembersReturnDirection()
    {
        (Room a, Room b) = TwoRoomsEast();
        Player player = new(a);

        bool moved = player.TryMove(Room.EAST, out _, out bool fatal);

        Assert.True(moved);
        Assert.False(fatal);
        Assert.Same(b, player.CurrentRoom);
        Assert.Equal(Room.WEST, player.ReturnDirection);
    }

    [Fact]
    public void R02_TryMove_NoExit_StaysPut()
    {
        (Room a, _) = TwoRoomsEast();
        Player player = new(a);

        bool moved = player.TryMove(Room.NORTH, out _, out _);

        Assert.False(moved);
        Assert.Same(a, player.CurrentRoom);
    }

    [Fact]
    public void R02_TryMove_UnknownDirection_Fails()
    {
        (Room a, _) = TwoRoomsEast();
        Player player = new(a);
        Assert.False(player.TryMove("UP", out _, out _));
    }

    // ===================== ITEMS AND INVENTORY =========================
    [Fact]
    public void R03_TryTake_MovesTheSameObject()
    {
        Room a = new("A", "Room A");
        Item coin = new("Old Coin", "A coin");
        a.PlaceItem(coin);
        Player player = new(a);

        Assert.True(player.TryTake("old coin", out _));      // case-insensitive
        Assert.True(player.Carries(coin));
        Assert.DoesNotContain(coin, a.Items);
    }

    [Fact]
    public void R03_TryTake_MissingItem_Fails()
    {
        Player player = new(new Room("A", "Room A"));
        Assert.False(player.TryTake("Sword", out _));
    }

    [Fact]
    public void R03_TryDrop_PutsItemBackInRoom()
    {
        Room a = new("A", "Room A");
        Item coin = new("Old Coin", "A coin");
        Player player = PlayerCarrying(a, coin);

        Assert.True(player.TryDrop("Old Coin", out _));
        Assert.Contains(coin, a.Items);
        Assert.False(player.Carries(coin));
    }

    [Fact]
    public void R03_PlaceItem_Duplicate_Throws()
    {
        Room a = new("A", "Room A");
        Item coin = new("Old Coin", "A coin");
        a.PlaceItem(coin);
        Assert.Throws<InvalidOperationException>(() => a.PlaceItem(coin));
    }

    // ===================== INHERITANCE / POLYMORPHISM ==================
    [Fact]
    public void R04_PlainItem_CannotBeUsed()
    {
        Room a = new("A", "Room A");
        Item coin = new("Old Coin", "A coin");
        Player player = PlayerCarrying(a, coin);

        Assert.False(coin.TryUse(player, null, out string message));
        Assert.Contains("cannot use", message);
    }

    [Fact]
    public void R04_Lamp_UseTurnsItOn()
    {
        Room a = new("A", "Room A");
        Lamp lamp = new("Lamp", "A lamp");
        Player player = PlayerCarrying(a, lamp);

        Assert.True(lamp.TryUse(player, null, out _));
        Assert.True(lamp.IsOn);
    }

    [Fact]
    public void R04_Lamp_RejectsATarget()
    {
        Room a = new("A", "Room A");
        Lamp lamp = new("Lamp", "A lamp");
        Player player = PlayerCarrying(a, lamp);

        Assert.False(lamp.TryUse(player, "goblin", out _));
        Assert.False(lamp.IsOn);
    }

    [Fact]
    public void R04_Item_SameCallThroughBaseType_RunsOverride()
    {
        Room a = new("A", "Room A");
        Item asItem = new Lamp("Lamp", "A lamp");          // variable type: Item
        Player player = PlayerCarrying(a, asItem);

        asItem.TryUse(player, null, out _);                // runs Lamp.TryUse

        Assert.True(((Lamp)asItem).IsOn);
    }

    [Fact]
    public void R05_Potion_WhenHealthy_IsNotConsumed()
    {
        Room a = new("A", "Room A");
        Potion potion = new("Potion", "Red");
        Player player = PlayerCarrying(a, potion);

        Assert.False(potion.TryUse(player, null, out _));
        Assert.True(player.Carries(potion));
    }

    [Fact]
    public void R05_Potion_WhenWounded_HealsAndIsConsumed()
    {
        Room a = new("A", "Room A");
        Potion potion = new("Potion", "Red");
        Player player = PlayerCarrying(a, potion);
        player.ReceiveGoblinAttack();
        Assert.Equal(PlayerHealth.Wounded, player.Health);

        Assert.True(potion.TryUse(player, null, out _));

        Assert.Equal(PlayerHealth.Healthy, player.Health);
        Assert.False(player.Carries(potion));
    }

    // ===================== DOORS, KEYS, LEVER ==========================
    [Fact]
    public void R06_LockedDoor_NeedsTheExactKeyObject()
    {
        (Room a, _) = TwoRoomsEast();
        Item realKey = new("Iron Key", "The real key");
        Item fakeKey = new("Iron Key", "Same name, different object");
        Door door = new("Iron Door", realKey);
        a.AttachDoor(Room.EAST, door);
        Player player = PlayerCarrying(a, fakeKey);

        Assert.False(door.TryOpen(player, out _));
        Assert.True(door.IsLocked);
        Assert.False(door.IsOpen);
    }

    [Fact]
    public void R06_LockedDoor_OpensWithRealKey_AndNeverLockedAndOpen()
    {
        (Room a, Room b) = TwoRoomsEast();
        Item key = new("Iron Key", "The key");
        Door door = new("Iron Door", key);
        a.AttachDoor(Room.EAST, door);
        Player player = PlayerCarrying(a, key);

        Assert.False(player.TryMove(Room.EAST, out _, out _));   // closed door blocks
        Assert.True(door.TryOpen(player, out _));

        Assert.True(door.IsOpen);
        Assert.False(door.IsLocked);
        Assert.Same(door, b.GetDoor(Room.WEST));                 // one Door shared by both rooms
        Assert.True(player.TryMove(Room.EAST, out _, out _));
    }

    [Fact]
    public void R07_Lever_OpensNewPassage_OnlyOnce()
    {
        Room a = new("A", "Room A");
        Room b = new("B", "Room B");
        Lever lever = new("Lever", a, b, Room.NORTH);
        Assert.False(lever.IsActivated);

        Assert.True(lever.TryInteract(out _));
        Assert.Same(b, a.North);
        Assert.Same(a, b.South);
        Assert.True(lever.IsActivated);

        Assert.False(lever.TryInteract(out _));                  // already pulled
    }

    // ===================== GOBLIN, WEAPON, HEALTH ======================
    [Fact]
    public void R08_Goblin_FirstWounds_SecondDefeats_AndBlocksMovement()
    {
        (Room a, _) = TwoRoomsEast();
        a.PlaceGoblin(new Goblin("Goblin", Room.EAST));
        Player player = new(a);

        Assert.False(player.TryMove(Room.EAST, out _, out bool fatal1));
        Assert.False(fatal1);
        Assert.Equal(PlayerHealth.Wounded, player.Health);
        Assert.Same(a, player.CurrentRoom);

        Assert.False(player.TryMove(Room.EAST, out _, out bool fatal2));
        Assert.True(fatal2);
        Assert.True(player.IsDefeated);
    }

    [Fact]
    public void R08_Weapon_DefeatsGoblin_AndClearsThePath()
    {
        (Room a, Room b) = TwoRoomsEast();
        a.PlaceGoblin(new Goblin("Goblin", Room.EAST));
        Weapon weapon = new("Weapon", "Sharp");
        Player player = PlayerCarrying(a, weapon);

        Assert.True(weapon.TryUse(player, "goblin", out _));
        Assert.Empty(a.Goblins);
        Assert.True(player.TryMove(Room.EAST, out _, out _));
        Assert.Same(b, player.CurrentRoom);
    }

    [Fact]
    public void R08_Weapon_WithoutTarget_Fails()
    {
        Room a = new("A", "Room A");
        Weapon weapon = new("Weapon", "Sharp");
        Player player = PlayerCarrying(a, weapon);

        Assert.False(weapon.TryUse(player, null, out _));
    }

    // ===================== CHEST AND VICTORY ===========================
    [Fact]
    public void R09_Chest_WithoutKey_StaysLocked()
    {
        Room a = new("A", "Room A");
        Item key = new("Chest Key", "Key");
        Item treasure = new("Treasure", "Gold");
        TreasureChest chest = new("Treasure Chest", key, treasure);
        a.PlaceChest(chest);
        Player player = new(a);

        Assert.False(chest.TryOpen(player, out _));
        Assert.True(chest.IsLocked);
        Assert.Same(treasure, chest.ContainedTreasure);
    }

    [Fact]
    public void R09_Chest_WithKey_ReleasesTheSameTreasure_ThenVictoryCondition()
    {
        Room a = new("A", "Room A");
        Item key = new("Chest Key", "Key");
        Item treasure = new("Treasure", "Gold");
        TreasureChest chest = new("Treasure Chest", key, treasure);
        a.PlaceChest(chest);
        Player player = PlayerCarrying(a, key);

        Assert.True(chest.TryOpen(player, out _));
        Assert.Contains(treasure, a.Items);
        Assert.Null(chest.ContainedTreasure);
        Assert.False(player.Carries(treasure));                  // not a win yet

        Assert.True(player.TryTake("Treasure", out _));
        Assert.True(player.Carries(treasure));                   // Victory = carrying it
    }

    // ===================== LIGHT (GRUE RULE) ===========================
    [Fact]
    public void R10_HasLight_DarkRoomNeedsALitLamp()
    {
        Room dark = new("Archive", "Dark", isLit: false);
        Lamp lamp = new("Lamp", "A lamp");
        Player player = PlayerCarrying(dark, lamp);

        Assert.False(Program.HasLight(player));
        lamp.TryUse(player, null, out _);
        Assert.True(Program.HasLight(player));
        lamp.TryUse(player, null, out string message);
        Assert.False(Program.HasLight(player));
        Assert.Contains("falls dark", message);
    }

    // ===================== COMMAND PARSING =============================
    [Theory]
    [InlineData("lamp", "lamp", null)]
    [InlineData("weapon on goblin", "weapon", "goblin")]
    [InlineData("old coin ON iron door", "old coin", "iron door")]
    public void R11_UseCommand_ParsesValidInput(string input, string item, string? target)
    {
        Assert.True(UseCommand.TryParseArguments(input, out string itemName, out string? targetName));
        Assert.Equal(item, itemName);
        Assert.Equal(target, targetName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("on goblin")]
    [InlineData("weapon on")]
    [InlineData("weapon on goblin on lamp")]
    public void R11_UseCommand_RejectsBadInput(string input)
    {
        Assert.False(UseCommand.TryParseArguments(input, out _, out _));
    }
}
