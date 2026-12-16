using c5m._2d6Dungeon.Game;
using Xunit;

namespace _2d6_dungeon_service.Tests;

/// <summary>
/// Tests for Adventurer.WaitForPatrol, used when waiting for a patrol at a locked door (issue #329).
/// </summary>
public class PatrolWaitTests
{
    [Fact]
    public void WaitForPatrol_WithLastRation_UsesRationAndHeals()
    {
        var adventurer = new Adventurer { Rations = 1, MaxHealthPoints = 10, HealthPoints = 5 };

        var result = adventurer.WaitForPatrol(useRation: true);

        Assert.True(result.UsedRation);
        Assert.Equal(2, result.Healed);
        Assert.Equal(0, result.Damage);
        Assert.Equal(0, adventurer.Rations);
        Assert.Equal(7, adventurer.HealthPoints);
    }

    [Fact]
    public void WaitForPatrol_WithSeveralRations_UsesOneRation()
    {
        var adventurer = new Adventurer { Rations = 3, MaxHealthPoints = 10, HealthPoints = 5 };

        var result = adventurer.WaitForPatrol(useRation: true);

        Assert.True(result.UsedRation);
        Assert.Equal(2, adventurer.Rations);
    }

    [Theory]
    [InlineData(10, 0)]
    [InlineData(9, 1)]
    [InlineData(8, 2)]
    [InlineData(3, 2)]
    public void WaitForPatrol_WithRation_ReportsHealthPointsReallyHealed(int startHp, int expectedHealed)
    {
        var adventurer = new Adventurer { Rations = 2, MaxHealthPoints = 10, HealthPoints = startHp };

        var result = adventurer.WaitForPatrol(useRation: true);

        Assert.Equal(expectedHealed, result.Healed);
        Assert.Equal(startHp + expectedHealed, adventurer.HealthPoints);
    }

    [Fact]
    public void WaitForPatrol_ChoosingNoRation_TakesDamageAndKeepsRations()
    {
        var adventurer = new Adventurer { Rations = 2, Level = 3, MaxHealthPoints = 10, HealthPoints = 10 };

        var result = adventurer.WaitForPatrol(useRation: false);

        Assert.False(result.UsedRation);
        Assert.Equal(0, result.Healed);
        Assert.Equal(6, result.Damage);
        Assert.Equal(2, adventurer.Rations);
        Assert.Equal(4, adventurer.HealthPoints);
    }

    [Fact]
    public void WaitForPatrol_WithNoRationLeft_TakesDamage()
    {
        var adventurer = new Adventurer { Rations = 0, Level = 1, MaxHealthPoints = 10, HealthPoints = 10 };

        var result = adventurer.WaitForPatrol(useRation: true);

        Assert.False(result.UsedRation);
        Assert.Equal(2, result.Damage);
        Assert.Equal(0, adventurer.Rations);
        Assert.Equal(8, adventurer.HealthPoints);
    }
}
