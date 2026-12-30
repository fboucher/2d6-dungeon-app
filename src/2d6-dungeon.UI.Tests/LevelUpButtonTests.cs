using c5m._2d6Dungeon.Game;
using c5m._2d6Dungeon.UI.Components.Shared;
using Xunit;

namespace c5m._2d6Dungeon.UI.Tests;

/// <summary>
/// The "+" level-up button on the adventurer card shows only once the adventurer has the XP to level up.
/// </summary>
public class LevelUpButtonTests
{
    private static Game.Adventurer Hero(int level, int xp) => new("Hero") { Level = level, XP = xp };

    [Theory]
    [InlineData(1, 99, false)]
    [InlineData(1, 100, true)]
    [InlineData(10, 100000, false)]
    public async Task The_button_shows_only_when_the_adventurer_can_level_up(int level, int xp, bool shown)
    {
        await using var card = new ComponentHost<AdventurerCard>();
        await card.Render(("Player", Hero(level, xp)), ("Extented", true));

        Assert.Equal(shown, await card.HasButton("Level up!"));
    }

    [Fact]
    public async Task The_card_shows_the_level_title()
    {
        await using var card = new ComponentHost<AdventurerCard>();
        await card.Render(("Player", Hero(4, 0)));

        Assert.Contains("Skilful", await card.Markup());
    }

    [Fact]
    public async Task The_button_opens_the_level_up_dialog()
    {
        await using var card = new ComponentHost<AdventurerCard>();
        await card.Render(("Player", Hero(1, 120)));

        // The test host keeps dialogs open, so the click never finishes: wait only for the dialog.
        _ = card.Click("Level up!");
        for (int i = 0; i < 50 && card.Dialogs.Count == 0; i++) await Task.Delay(20);

        Assert.Equal("Level up: 1 → 2, Novice", Assert.Single(card.Dialogs));
    }
}
