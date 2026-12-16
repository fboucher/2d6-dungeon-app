using c5m._2d6Dungeon.UI.Components.Pages;
using Microsoft.FluentUI.AspNetCore.Components;

namespace c5m._2d6Dungeon.UI.Tests;

/// <summary>
/// The play screen offers Save only once an adventure is loaded: with none there is nothing to write,
/// and saving it ended the session (#300). Without an adventure, Save is the one action of the page.
/// </summary>
public class PlaySaveTests
{
    private static (string, object?) AdventureId(int id) => (nameof(Play.AdventureId), id);

    [Fact]
    public async Task An_unknown_adventure_offers_no_save()
    {
        await using var page = new ComponentHost<Play>();
        // What both storage providers throw for an ID that has no row (ADR 0001, "Provider behaviour").
        page.Data.FailingAdventures[404] = new InvalidOperationException("Sequence contains no elements");

        await page.Render(AdventureId(404));

        Assert.Equal(0, await page.Count("fluent-button"));
    }

    [Fact]
    public async Task A_rejected_newer_save_shows_why_and_offers_no_save()
    {
        await using var page = new ComponentHost<Play>();
        var rejection = new UnsupportedSaveVersionException(2, 1);
        page.Data.FailingAdventures[1] = rejection;

        await page.Render(AdventureId(1));

        Assert.Contains(rejection.Message, await page.Markup());
        Assert.Equal(0, await page.Count("fluent-button"));
    }

    [Fact]
    public async Task Save_appears_once_the_adventure_has_loaded()
    {
        await using var page = new ComponentHost<Play>();
        var slow = page.Data.HoldAdventure(1);
        var render = page.Render(AdventureId(1));

        Assert.Equal(0, await page.Count("fluent-button"));

        await page.Invoke(() => { slow.SetResult(); return Task.CompletedTask; });
        await render;
        await page.ClickFirstButton();

        Assert.Equal(1, Assert.Single(page.Data.SavedAdventures).Id);
    }

    [Fact]
    public async Task A_failed_save_keeps_the_session_tells_the_player_and_can_be_tried_again()
    {
        await using var page = new ComponentHost<Play>();
        await page.Render(AdventureId(1));

        // What the HTTP provider throws when the write is refused or Data API Builder is down (#314).
        page.Data.SaveFailure = new HttpRequestException("Response status code does not indicate success: 404 (Not Found).");
        await page.ClickFirstButton();

        Assert.Empty(page.Data.SavedAdventures);
        Assert.Equal(ToastIntent.Error, Assert.Single(page.Toasts).Intent);
        Assert.Contains("not saved", Assert.Single(page.Toasts).Text);

        page.Data.SaveFailure = null;
        await page.ClickFirstButton();

        Assert.Equal(1, Assert.Single(page.Data.SavedAdventures).Id);
        Assert.Equal(ToastIntent.Success, page.Toasts.Last().Intent);
    }
}
