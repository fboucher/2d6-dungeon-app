using c5m._2d6Dungeon.domain;
using c5m._2d6Dungeon.UI.Components.Pages;
using c5m._2d6Dungeon.UI.Components.Shared;
using Microsoft.AspNetCore.Components;

namespace c5m._2d6Dungeon.UI.Tests;

/// <summary>
/// An interactive router keeps a page when only its route parameters change, as a jump through
/// the browser history does between two adventures. The page has to show the new URL's state.
/// </summary>
public class RouteParameterTests
{
    private const string Notes = "fluent-text-area";
    private const string NameField = "fluent-text-field";

    private static (string, object?) AdventureId(int id) => (nameof(Play.AdventureId), id);

    private static (string, object?)[] Url(string state, string? adventurerId = null) =>
        [(nameof(TheAdventure.State), state), (nameof(TheAdventure.AdventurerId), adventurerId)];

    [Fact]
    public async Task Another_adventure_id_shows_that_adventure()
    {
        await using var page = new ComponentHost<Play>();
        await page.Render(AdventureId(2));

        await page.Render(AdventureId(1));

        var notes = await page.Values(Notes);
        Assert.Contains(FakeD6Service.NotesOf(1), notes);
        Assert.DoesNotContain(FakeD6Service.NotesOf(2), notes);
        var card = Assert.Single(await page.Components<AdventurerCard>(), card => card.Extented);
        Assert.Equal(FakeD6Service.AdventurerName(1), card.Player.Name);
    }

    [Fact]
    public async Task Saving_after_the_id_changed_saves_the_adventure_of_the_url()
    {
        await using var page = new ComponentHost<Play>();
        await page.Render(AdventureId(2));
        await page.Type(Notes, FakeD6Service.NotesOf(2), "typed in adventure 2");
        await page.Render(AdventureId(1));

        await page.ClickFirstButton();

        Assert.Equal((1, FakeD6Service.NotesOf(1)), Assert.Single(page.Data.SavedAdventures));
    }

    [Fact]
    public async Task An_adventure_that_loads_late_does_not_replace_the_one_of_the_url()
    {
        await using var page = new ComponentHost<Play>();
        var slow = page.Data.HoldAdventure(1);
        var first = page.Render(AdventureId(1));
        var second = page.Render(AdventureId(2));

        await page.Invoke(() => { slow.SetResult(); return Task.CompletedTask; });
        await Task.WhenAll(first, second);
        await page.ClickFirstButton();

        Assert.Contains(FakeD6Service.NotesOf(2), await page.Values(Notes));
        Assert.Equal(2, Assert.Single(page.Data.SavedAdventures).Id);
    }

    [Fact]
    public async Task A_map_being_drawn_stops_when_the_id_changes()
    {
        await using var page = new ComponentHost<Play>();
        var slow = page.Scripts.HoldNext("DrawRoom");
        await page.Render(AdventureId(1));
        await page.Render(AdventureId(2));
        var before = page.Scripts.Calls.Count;

        await page.Invoke(() => { slow.SetResult(); return Task.CompletedTask; });

        Assert.DoesNotContain(page.Scripts.Calls.Skip(before),
            call => call.Identifier == "DrawRoom" && Equals(call.Args[0], FakeD6Service.RoomColumn(1)));
        Assert.Contains(page.Scripts.Calls,
            call => call.Identifier == "DrawRoom" && Equals(call.Args[0], FakeD6Service.RoomColumn(2)));
    }

    // Winning a fight saves first; the adventure on screen may change before the save is done.
    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public async Task A_fight_that_has_left_the_screen_opens_no_dialog(bool leaves, int dialogs)
    {
        await using var page = new ComponentHost<Combat>();
        var save = new TaskCompletionSource();
        var combat = new CombatState(new c5m._2d6Dungeon.Game.Adventurer(FakeD6Service.AdventurerName(1)))
        {
            Creature = new Creature
            {
                id = 1, name = "Rat", level = 1, creature_type = "beast", health_points = 0,
                interrupt1 = "", interrupt2 = "", manoeuvre1 = "", manoeuvre2 = "",
            },
            FirstFighter = FighterType.Adventurer,
            CurrentFighter = FighterType.Adventurer, TurnCounter = 1,
        };
        await page.Render(
            (nameof(Combat.CombatState), combat),
            (nameof(Combat.OnJournalLog), new EventCallback<string>(null, (Func<string, Task>)(_ => save.Task))));
        var creature = Assert.Single(await page.Components<CreatureCard>());
        var victory = Task.CompletedTask;
        await page.Invoke(() =>
        {
            victory = creature.OnHealthDepleted.InvokeAsync();
            return Task.CompletedTask;
        });

        if (leaves)
        {
            await page.Remove();
        }

        await page.Invoke(() => { save.SetResult(); return Task.CompletedTask; });

        Assert.Equal(dialogs, page.Dialogs.Count);
    }

    [Fact]
    public async Task The_same_adventure_id_keeps_what_was_not_saved()
    {
        await using var page = new ComponentHost<Play>();
        await page.Render(AdventureId(1));
        await page.Type(Notes, FakeD6Service.NotesOf(1), "not saved yet");

        await page.Render(AdventureId(1));

        Assert.Contains("not saved yet", await page.Values(Notes));
        Assert.Equal([1], page.Data.LoadedAdventures);
    }

    [Fact]
    public async Task An_adventurer_id_in_the_url_selects_that_adventurer()
    {
        await using var page = new ComponentHost<TheAdventure>();
        await page.Render(Url("new"));

        await page.Render(Url("new", "5"));

        var card = Assert.Single(await page.Components<AdventurerCard>());
        Assert.Equal(FakeD6Service.AdventurerName(5), card.Player.Name);
    }

    [Fact]
    public async Task A_url_without_an_adventurer_id_offers_the_choice_again()
    {
        await using var page = new ComponentHost<TheAdventure>();
        await page.Render(Url("new", "5"));

        await page.Render(Url("new"));

        Assert.Empty(await page.Components<AdventurerCard>());
        Assert.Single(await page.Components<AdventurerPicker>());
    }

    [Fact]
    public async Task Another_adventurer_id_replaces_the_adventurer_and_the_adventure_name()
    {
        await using var page = new ComponentHost<TheAdventure>();
        await page.Render(Url("new", "5"));

        await page.Render(Url("new", "7"));

        var card = Assert.Single(await page.Components<AdventurerCard>());
        Assert.Equal(FakeD6Service.AdventurerName(7), card.Player.Name);
        Assert.Contains($"{FakeD6Service.AdventurerName(7)} adventure", await page.Values(NameField));
    }

    [Fact]
    public async Task Coming_from_the_list_selects_the_adventurer_of_the_url()
    {
        await using var page = new ComponentHost<TheAdventure>();
        await page.Render(Url("list"));

        await page.Render(Url("new", "5"));

        var card = Assert.Single(await page.Components<AdventurerCard>());
        Assert.Equal(FakeD6Service.AdventurerName(5), card.Player.Name);
    }

    [Fact]
    public async Task The_same_url_keeps_what_was_typed()
    {
        await using var page = new ComponentHost<TheAdventure>();
        await page.Render(Url("new", "5"));
        await page.Type(NameField, $"{FakeD6Service.AdventurerName(5)} adventure", "My own name");

        await page.Render(Url("new", "5"));

        Assert.Contains("My own name", await page.Values(NameField));
    }
}
