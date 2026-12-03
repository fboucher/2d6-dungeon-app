using System;
using c5m._2d6Dungeon;
using Xunit;

namespace _2d6_dungeon_service.Tests;

/// <summary>
/// Tests for DiceResult class, verifying dice rolling mechanics and classification logic.
/// 
/// Note: deterministic tests pass their own die to Roll1Dice/Roll2Dice, so nothing is shared
/// with tests running in parallel and nothing needs resetting.
/// </summary>
public class DiceResultTests
{
    [Fact]
    public void ToDiceSet_ShouldReturnFormattedString()
    {
        // Arrange
        var diceResult = new DiceResult
        {
            PrimaryDice = 3,
            SecondaryDice = 4
        };

        // Act
        var result = diceResult.ToDiceSet();

        // Assert
        Assert.Equal("3-4", result);
    }

    [Fact]
    public void Roll2Dice_DoubleSix_ShouldClassifyCorrectly()
    {
        // Arrange: a die that returns 6 every time
        Func<int> die = () => 6;

        // Act
        var result = DiceResult.Roll2Dice(die);

        // Assert
        Assert.Equal(6, result.PrimaryDice);
        Assert.Equal(6, result.SecondaryDice);
        Assert.True(result.IsDouble);
        Assert.True(result.IsDoubleSix);
        Assert.False(result.IsOneDiceOne);
    }

    [Fact]
    public void Roll2Dice_DoubleNonSix_ShouldClassifyCorrectly()
    {
        // Arrange
        Func<int> die = () => 3;

        // Act
        var result = DiceResult.Roll2Dice(die);

        // Assert
        Assert.Equal(3, result.PrimaryDice);
        Assert.Equal(3, result.SecondaryDice);
        Assert.True(result.IsDouble);
        Assert.False(result.IsDoubleSix);
        Assert.False(result.IsOneDiceOne);
    }

    [Fact]
    public void Roll2Dice_OneDiceOne_ShouldClassifyCorrectly()
    {
        // Arrange
        var rollCount = 0;
        Func<int> die = () =>
        {
            rollCount++;
            return rollCount == 1 ? 1 : 4;
        };

        // Act
        var result = DiceResult.Roll2Dice(die);

        // Assert
        Assert.Equal(1, result.PrimaryDice);
        Assert.Equal(4, result.SecondaryDice);
        Assert.False(result.IsDouble);
        Assert.False(result.IsDoubleSix);
        Assert.True(result.IsOneDiceOne);
    }

    [Fact]
    public void Roll2Dice_StandardRoll_ShouldClassifyCorrectly()
    {
        // Arrange
        var rollCount = 0;
        Func<int> die = () =>
        {
            rollCount++;
            return rollCount == 1 ? 2 : 5;
        };

        // Act
        var result = DiceResult.Roll2Dice(die);

        // Assert
        Assert.Equal(2, result.PrimaryDice);
        Assert.Equal(5, result.SecondaryDice);
        Assert.False(result.IsDouble);
        Assert.False(result.IsDoubleSix);
        Assert.False(result.IsOneDiceOne);
    }

    [Fact]
    public void Roll1Dice_ShouldReturnCorrectValue()
    {
        // Arrange
        Func<int> die = () => 5;

        // Act
        var result = DiceResult.Roll1Dice(die);

        // Assert
        Assert.Equal(5, result.PrimaryDice);
        Assert.Equal(0, result.SecondaryDice);
        Assert.Equal(DiceRolled.OneD6, result.DiceRolled);
    }

    [Fact]
    public void RollDice_WithoutADie_ShouldRollOneToSix()
    {
        var two = DiceResult.Roll2Dice();
        var one = DiceResult.Roll1Dice();

        Assert.InRange(two.PrimaryDice, 1, 6);
        Assert.InRange(two.SecondaryDice, 1, 6);
        Assert.InRange(one.PrimaryDice, 1, 6);
        Assert.Equal(0, one.SecondaryDice);
    }
}
