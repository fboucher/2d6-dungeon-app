using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using c5m._2d6Dungeon;
using c5m._2d6Dungeon.domain;
using c5m._2d6Dungeon.Game;
using Xunit;

namespace _2d6_dungeon_service.Tests;

/// <summary>
/// Tests for GameTurn class, verifying game state transitions and turn mechanics.
/// 
/// Mocking Strategy:
/// - Uses MockD6Service to inject test implementations of ID6Service
/// - Sets GameTurn.RollDie on the test's own instance for deterministic dice rolls
/// </summary>
public class GameTurnTests
{
    [Fact]
    public async Task ContinueTurn_RollRoomDefinition_ShouldUseMockedD6Service()
    {
        // Arrange
        var mockD6Service = new MockD6Service();
        var gameTurn = new GameTurn
        {
            d6Service = mockD6Service,
            NextAction = ActionType.RollRoomDefinition,
            CurrentRoom = new MappedRoom
            {
                Width = 4,
                Height = 5
            }
        };

        var diceResult = new DiceResult
        {
            PrimaryDice = 3,
            SecondaryDice = 4,
            DiceRolled = DiceRolled.TwoD6
        };

        var dungeon = new Dungeon();

        mockD6Service.RollRoomFunc = (roll, size) => Task.FromResult(new Room
        {
            id = 42,
            roll = roll,
            exits = "W E",
            level = 1,
            room_type = "Library",
            is_unique = true,
            encounter = "A quiet goblin reading a book.",
            description = "Smells like old paper."
        });

        // Act
        var result = await gameTurn.ContinueTurn(diceResult, dungeon);

        // Assert
        Assert.NotNull(result.CurrentRoom);
        Assert.Equal("Smells like old paper.", result.CurrentRoom.Description);
        Assert.Equal("A quiet goblin reading a book.", result.CurrentRoom.Encounter);
        Assert.True(result.CurrentRoom.IsUnique);
        Assert.Equal("Library", result.CurrentRoom.RoomType);
    }

    [Fact]
    public async Task ContinueTurn_RolledForRoom_DoubleSix_ShouldSetDrawRoom()
    {
        // Arrange
        var gameTurn = new GameTurn
        {
            NextAction = ActionType.RollForARoom,
            CurrentRoom = new MappedRoom()
        };

        var diceResult = new DiceResult
        {
            PrimaryDice = 6,
            SecondaryDice = 6,
            IsDouble = true,
            IsDoubleSix = true,
            IsOneDiceOne = false
        };

        // Act
        var result = await gameTurn.ContinueTurn(diceResult, new Dungeon());

        // Assert
        Assert.Equal(ActionType.DrawRoom, result.NextAction);
        Assert.Equal(6, result.CurrentRoom!.Width);
        Assert.Equal(6, result.CurrentRoom.Height);
        Assert.False(result.CurrentRoom.IsCorridor);
    }

    [Fact]
    public async Task ContinueTurn_RolledForRoom_NonSixDouble_ShouldSetDoubleSizedRoom()
    {
        // Arrange
        var gameTurn = new GameTurn
        {
            NextAction = ActionType.RollForARoom,
            CurrentRoom = new MappedRoom()
        };

        var diceResult = new DiceResult
        {
            PrimaryDice = 4,
            SecondaryDice = 4,
            IsDouble = true,
            IsDoubleSix = false,
            IsOneDiceOne = false
        };

        // Act
        var result = await gameTurn.ContinueTurn(diceResult, new Dungeon());

        // Assert
        Assert.Equal(ActionType.DoubleSizedRoom, result.NextAction);
    }

    [Fact]
    public async Task ContinueTurn_RolledForRoom_OneDiceOne_ShouldSetRollForExitsAndCorridor()
    {
        // Arrange
        var gameTurn = new GameTurn
        {
            NextAction = ActionType.RollForARoom,
            CurrentRoom = new MappedRoom()
        };

        var diceResult = new DiceResult
        {
            PrimaryDice = 1,
            SecondaryDice = 4,
            IsDouble = false,
            IsDoubleSix = false,
            IsOneDiceOne = true
        };

        // Act
        var result = await gameTurn.ContinueTurn(diceResult, new Dungeon());

        // Assert
        Assert.Equal(ActionType.RollForExits, result.NextAction);
        Assert.Equal(1, result.CurrentRoom!.Width);
        Assert.Equal(4, result.CurrentRoom.Height);
        Assert.True(result.CurrentRoom.IsCorridor);
    }

    [Fact]
    public async Task ContinueTurn_RolledForRoom_Standard_ShouldSetDrawRoom()
    {
        // Arrange
        var gameTurn = new GameTurn
        {
            NextAction = ActionType.RollForARoom,
            CurrentRoom = new MappedRoom()
        };

        var diceResult = new DiceResult
        {
            PrimaryDice = 2,
            SecondaryDice = 5,
            IsDouble = false,
            IsDoubleSix = false,
            IsOneDiceOne = false
        };

        // Act
        var result = await gameTurn.ContinueTurn(diceResult, new Dungeon());

        // Assert
        Assert.Equal(ActionType.DrawRoom, result.NextAction);
        Assert.Equal(2, result.CurrentRoom!.Width);
        Assert.Equal(5, result.CurrentRoom.Height);
        Assert.False(result.CurrentRoom.IsCorridor);
    }

    [Fact]
    public async Task ContinueTurn_FinishDoubleSizedRoom_ShouldSumDiceAndSetDrawRoom()
    {
        // Arrange
        var gameTurn = new GameTurn
        {
            NextAction = ActionType.DoubleSizedRoom,
            CurrentRoom = new MappedRoom(),
            LastDiceResult = new DiceResult
            {
                PrimaryDice = 3,
                SecondaryDice = 3,
                IsDouble = true
            }
        };

        var secondRoll = new DiceResult
        {
            PrimaryDice = 4,
            SecondaryDice = 2
        };

        // Act
        var result = await gameTurn.ContinueTurn(secondRoll, new Dungeon());

        // Assert
        Assert.Equal(ActionType.DrawRoom, result.NextAction);
        Assert.Equal(7, result.LastDiceResult!.PrimaryDice);
        Assert.Equal(5, result.LastDiceResult.SecondaryDice);
        Assert.Equal(7, result.CurrentRoom!.Width);
        Assert.Equal(5, result.CurrentRoom.Height);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(3, 1)]
    [InlineData(5, 2)]
    [InlineData(6, 2)]
    [InlineData(4, 3)]
    public async Task ContinueTurn_RollForExits_ShouldSetCorrectExitCounts(int diceValue, int expectedExits)
    {
        // Arrange
        var gameTurn = new GameTurn
        {
            NextAction = ActionType.RollForExits,
            CurrentRoom = new MappedRoom
            {
                IsCorridor = false
            }
        };

        var diceResult = new DiceResult
        {
            PrimaryDice = diceValue
        };

        // Act
        var result = await gameTurn.ContinueTurn(diceResult, new Dungeon());

        // Assert
        Assert.Equal(expectedExits, result.CurrentRoom!.ExitsCount);
        Assert.Equal(ActionType.Encounter, result.NextAction);
    }

    [Fact]
    public async Task ContinueTurn_RollForExits_Corridor_ShouldTransitionToEndOfTurn()
    {
        // Arrange
        var gameTurn = new GameTurn
        {
            NextAction = ActionType.RollForExits,
            CurrentRoom = new MappedRoom
            {
                IsCorridor = true
            }
        };

        var diceResult = new DiceResult
        {
            PrimaryDice = 3
        };

        // Act
        var result = await gameTurn.ContinueTurn(diceResult, new Dungeon());

        // Assert
        Assert.Equal(ActionType.EndOfTurn, result.NextAction);
    }

    [Theory]
    [InlineData(6, "All doors in this room are locked!")]
    [InlineData(5, "Reinforced doors are locked.")]
    [InlineData(4, "Metal doors are locked.")]
    [InlineData(3, "No doors are locked.")]
    public async Task ContinueTurn_RollForLocks_ShouldSetLockRollAndMessage(int diceValue, string expectedMessage)
    {
        // Arrange
        var gameTurn = new GameTurn
        {
            NextAction = ActionType.RollForLocks,
            CurrentRoom = new MappedRoom()
        };

        var diceResult = new DiceResult
        {
            PrimaryDice = diceValue
        };

        // Act
        var result = await gameTurn.ContinueTurn(diceResult, new Dungeon());

        // Assert
        Assert.Equal(diceValue, result.CurrentRoom!.LockRoll);
        Assert.Equal(ActionType.Encounter, result.NextAction);
        Assert.Equal(expectedMessage, result.Message);
    }

    [Fact]
    public async Task ContinueTurn_RollRoomDefinition_UniqueRoomNotUsed_ShouldClaimAndMarkAsUsed()
    {
        // Arrange
        var mockD6Service = new MockD6Service();
        var gameTurn = new GameTurn
        {
            d6Service = mockD6Service,
            NextAction = ActionType.RollRoomDefinition,
            CurrentRoom = new MappedRoom { Width = 4, Height = 5 } // Area = 20 (regular)
        };

        var diceResult = new DiceResult { PrimaryDice = 3, SecondaryDice = 4 }; // Roll = 34
        var dungeon = new Dungeon(); // FloorLevel = 1

        mockD6Service.RollRoomFunc = (roll, size) => Task.FromResult(new Room
        {
            id = 100,
            roll = roll,
            is_unique = true,
            description = "Unique Library",
            room_type = "Library"
        });

        // Act
        var result = await gameTurn.ContinueTurn(diceResult, dungeon);

        // Assert
        Assert.True(dungeon.HasUsedUnique(100, 1));
        Assert.Equal("Unique Library", result.CurrentRoom!.Description);
    }

    [Fact]
    public async Task ContinueTurn_RollRoomDefinition_UniqueRoomUsed_ShouldReRollAndClaimUnused()
    {
        // Arrange
        var mockD6Service = new MockD6Service();
        var rollDieCount = 0;
        var gameTurn = new GameTurn
        {
            d6Service = mockD6Service,
            NextAction = ActionType.RollRoomDefinition,
            CurrentRoom = new MappedRoom { Width = 4, Height = 5 }, // Area = 20
            RollDie = () => ++rollDieCount == 1 ? 5 : 2 // Re-roll will be 5 and 2 (roll = 52)
        };

        var diceResult = new DiceResult { PrimaryDice = 3, SecondaryDice = 4 }; // Initial Roll = 34
        var dungeon = new Dungeon();
        dungeon.MarkUniqueUsed(100, 1); // 100 is already used!

        var rollRoomCalls = new List<(int roll, string size)>();
        mockD6Service.RollRoomFunc = (roll, size) =>
        {
            rollRoomCalls.Add((roll, size));
            if (roll == 34)
            {
                return Task.FromResult(new Room { id = 100, roll = roll, is_unique = true, description = "Used Room" });
            }
            else
            {
                return Task.FromResult(new Room { id = 101, roll = roll, is_unique = true, description = "Unused Room" });
            }
        };

        // Act
        var result = await gameTurn.ContinueTurn(diceResult, dungeon);

        // Assert
        Assert.True(dungeon.HasUsedUnique(101, 1));
        Assert.Equal("Unused Room", result.CurrentRoom!.Description);
        Assert.Equal(2, rollRoomCalls.Count); // Initial 34, then re-roll 52
        Assert.Equal(34, rollRoomCalls[0].roll);
        Assert.Equal(52, rollRoomCalls[1].roll);
    }

    [Fact]
    public async Task ContinueTurn_RollRoomDefinition_AllReRollsUsed_ShouldFallbackGracefully()
    {
        // Arrange
        var mockD6Service = new MockD6Service();
        var gameTurn = new GameTurn
        {
            d6Service = mockD6Service,
            NextAction = ActionType.RollRoomDefinition,
            CurrentRoom = new MappedRoom { Width = 4, Height = 5 },
            RollDie = () => 4 // Deterministic re-rolls: always roll 44
        };

        var diceResult = new DiceResult { PrimaryDice = 3, SecondaryDice = 4 };
        var dungeon = new Dungeon();
        
        // Mark all rooms as used
        dungeon.MarkUniqueUsed(100, 1);
        dungeon.MarkUniqueUsed(200, 1);

        var rollCount = 0;
        mockD6Service.RollRoomFunc = (roll, size) =>
        {
            rollCount++;
            int roomId = rollCount == 1 ? 100 : 200;
            return Task.FromResult(new Room
            {
                id = roomId,
                roll = roll,
                is_unique = true,
                description = $"Room {roomId}"
            });
        };

        // Act
        var result = await gameTurn.ContinueTurn(diceResult, dungeon);

        // Assert
        Assert.Equal(6, rollCount); // 1 initial + 5 re-rolls
        Assert.True(dungeon.HasUsedUnique(200, 1));
        Assert.Equal("Room 200", result.CurrentRoom!.Description);
    }

    [Fact]
    public async Task ContinueTurn_ReRoll_ShouldUseOnlyItsOwnDieWhileAnotherTurnRolls()
    {
        // Regression for #302: a second turn runs in the middle of the first one's room lookup.
        var firstReRoll = 0;
        var secondReRoll = 0;
        var dungeon = new Dungeon();
        dungeon.MarkUniqueUsed(100, 1);

        var second = ReRollingTurn(die: 6, roll =>
        {
            if (roll != 34) secondReRoll = roll;
            return Task.CompletedTask;
        });
        var first = ReRollingTurn(die: 2, async roll =>
        {
            if (roll == 34)
                await second.ContinueTurn(new DiceResult { PrimaryDice = 3, SecondaryDice = 4 }, dungeon);
            else
                firstReRoll = roll;
        });

        await first.ContinueTurn(new DiceResult { PrimaryDice = 3, SecondaryDice = 4 }, dungeon);

        Assert.Equal(22, firstReRoll);
        Assert.Equal(66, secondReRoll);
    }

    [Fact]
    public void RollDie_ByDefault_ShouldBeTheRealDie()
    {
        Assert.Equal(DiceResult.DefaultRollDie, new GameTurn().RollDie);
    }

    // A turn whose first room (roll 34) is a used unique one, so it re-rolls once with its own die.
    private static GameTurn ReRollingTurn(int die, Func<int, Task> onRollRoom) => new GameTurn
    {
        d6Service = new MockD6Service
        {
            RollRoomFunc = async (roll, size) =>
            {
                await onRollRoom(roll);
                return new Room { id = roll == 34 ? 100 : roll, roll = roll, is_unique = roll == 34 };
            }
        },
        NextAction = ActionType.RollRoomDefinition,
        CurrentRoom = new MappedRoom { Width = 4, Height = 5 },
        RollDie = () => die
    };

    [Fact]
    public void SetDungeonEntranceDoor_EnteredThroughCurtain_EntranceShouldBeCurtain()
    {
        // Arrange: the current room has a curtain on its East wall
        var fromRoom = new MappedRoom { Id = 1, Width = 4, Height = 3 };
        var fromExit = new Exit { Direction = Direction.East, ExitType = "curtain" };
        fromRoom.Exits = new Dictionary<Direction, Exit> { { Direction.East, fromExit } };
        var newRoom = new MappedRoom { Id = 2, Width = 3, Height = 3 };
        var entranceWall = GameTurn.GetOppositeDirection(fromExit.Direction);

        // Act
        GameTurn.SetDungeonEntranceDoor(newRoom, entranceWall, fromRoom.Id, fromExit.ExitType);

        // Assert: the entrance on the West wall is the same curtain, not an untyped door
        var entrance = newRoom.Exits![Direction.West];
        Assert.NotNull(entrance.ExitType);
        Assert.Equal("curtain", entrance.ExitType);
        Assert.Equal(fromRoom.Id, entrance.TargetRoomId);
    }

    [Theory]
    [InlineData("archway")]
    [InlineData("wooden")]
    [InlineData("metal")]
    [InlineData("reinforced")]
    [InlineData("curtain")]
    [InlineData("portcullis")]
    [InlineData("stone_slab")]
    public void SetDungeonEntranceDoor_ShouldMatchTypeOfDoorEnteredThrough(string doorType)
    {
        // Arrange
        var fromExit = new Exit { Direction = Direction.North, ExitType = doorType };
        var newRoom = new MappedRoom { Id = 2, Width = 5, Height = 4 };
        var entranceWall = GameTurn.GetOppositeDirection(fromExit.Direction);

        // Act
        GameTurn.SetDungeonEntranceDoor(newRoom, entranceWall, 1, fromExit.ExitType);

        // Assert
        var entrance = newRoom.Exits![entranceWall];
        Assert.Equal(fromExit.ExitType, entrance.ExitType);
        Assert.False(entrance.IsLocked); // the adventurer just came through it
    }
}

/// <summary>
/// Mock implementation of ID6Service for testing GameTurn logic.
/// 
/// Purpose:
/// This mock allows tests to control the behavior of ID6Service without depending on the
/// actual D6Service implementation, databases, or external services.
/// 
/// Design:
/// - RollRoomFunc can be configured per test to return specific Room data
/// - All other interface methods throw NotImplementedException because GameTurn tests
///   only exercise the RollRoom method; extending this mock requires implementing additional methods
/// 
/// Usage Example:
///   var mockService = new MockD6Service();
///   mockService.RollRoomFunc = (roll, size) => Task.FromResult(new Room { id = 42, ... });
///   var gameTurn = new GameTurn { d6Service = mockService };
/// </summary>
public class MockD6Service : ID6Service
{
    public Func<int, string, Task<Room>>? RollRoomFunc { get; set; }

    public Task<Room> RollRoom(int roll, string size)
    {
        if (RollRoomFunc != null)
        {
            return RollRoomFunc(roll, size);
        }
        return Task.FromResult(new Room
        {
            id = 1,
            roll = roll,
            exits = "W E",
            level = 1,
            room_type = "Standard",
            is_unique = false,
            encounter = "Nothing",
            description = "A standard room."
        });
    }

    // NotImplemented methods: These are not tested in GameTurnTests
    // Add implementations here when tests require them
    public Task<int> GetSaveGameCount() => throw new NotImplementedException();
    public Task<AdventureDTOList?> GetAdventurePreviews() => throw new NotImplementedException();
    public Task<Adventure> GetAdventure(int id) => throw new NotImplementedException();
    public Task<Adventure> AdventureSave(Adventure game) => throw new NotImplementedException();
    public Task<bool> AdventureDelete(int id) => throw new NotImplementedException();
    public Task<AdventurerDTOList?> GetAdventurerPreviews() => throw new NotImplementedException();
    public Task<Adventurer> GetAdventurer(int id) => throw new NotImplementedException();
    public Task<bool> SaveAdventurer(Adventurer player) => throw new NotImplementedException();
    public Task<int> AdventurerCreate(Adventurer player) => throw new NotImplementedException();
    public Task<bool> AdventurerDelete(int id) => throw new NotImplementedException();
    public Task<IQueryable<Creature>> GetCreatures() => throw new NotImplementedException();
    public Task<WeaponList> GetWeapons() => throw new NotImplementedException();
    public Task<WeaponManoeuvreList?> GetWeaponManoeuvreList(int weaponId, int level) => throw new NotImplementedException();
    public Task<WeaponManoeuvreList?> GetInitialWeaponManoeuvres(int weaponId) => throw new NotImplementedException();
    public Task<ArmourPieceList> GetArmourPieces() => throw new NotImplementedException();
    public Task<ArmourPieceList> GetInitialArmourPieces() => throw new NotImplementedException();
    public Task<MagicScrollList> GetMagicScrolls() => throw new NotImplementedException();
    public Task<MagicScrollList> GetInitialMagicScrolls() => throw new NotImplementedException();
    public Task<MagicPotion> GetInitialMagicPotion() => throw new NotImplementedException();
    public Task<List<MagicPotion>> GetMagicPotions() => throw new NotImplementedException();
    public Task<MetaTablesList> GetMetaTables() => throw new NotImplementedException();
    public Task<SimpleTable2D6?> GetTableData(string tableCode) => throw new NotImplementedException();
}
