using c5m._2d6Dungeon.UI.Components.Pages;
using Microsoft.FluentUI.AspNetCore.Components;

namespace c5m._2d6Dungeon.UI.Tests;

/// <summary>
/// The Dungeon theme is a class on the body, which an interactive router leaves there. The
/// settings page puts it on, and takes it off when it goes.
/// </summary>
public class SettingsThemeTests
{
    private const string Add = "document.body.classList.add('dungeon-theme')";
    private const string Remove = "document.body.classList.remove('dungeon-theme')";

    private static IEnumerable<string> Evaluated(ComponentHost<Settings> page) => page.Scripts.Calls
        .Where(call => call.Identifier == "eval")
        .Select(call => (string)call.Args[0]!);

    private static async Task ChooseDungeon(ComponentHost<Settings> page)
    {
        var select = Assert.Single(await page.Components<FluentSelect<Settings.CustomThemeOption>>());
        var dungeon = select.Items!.Single(theme => theme.Name == "Dungeon");

        await page.Invoke(() => select.SelectedOptionChanged.InvokeAsync(dungeon));
    }

    [Fact]
    public async Task Leaving_the_page_takes_the_dungeon_theme_off()
    {
        await using var page = new ComponentHost<Settings>();
        await page.Render();
        await ChooseDungeon(page);
        Assert.Equal(Add, Evaluated(page).Last());

        await page.Remove();

        Assert.Equal(Remove, Evaluated(page).Last());
    }

    [Fact]
    public async Task Leaving_with_the_circuit_gone_is_not_an_error()
    {
        await using var page = new ComponentHost<Settings>();
        await page.Render();
        await ChooseDungeon(page);
        page.Scripts.Disconnected = true;

        await page.Remove();

        Assert.Equal(Add, Evaluated(page).Last());
    }

    // A prerendered page is disposed without ever reaching a browser, where scripts cannot run.
    [Fact]
    public async Task A_page_that_never_reached_the_browser_runs_no_script()
    {
        object page = new Settings();

        if (page is IAsyncDisposable disposable)
        {
            await disposable.DisposeAsync();
        }
    }
}
