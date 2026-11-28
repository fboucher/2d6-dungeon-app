namespace c5m._2d6Dungeon.UI.Tests;

/// <summary>
/// One click in the documentation tree is one navigation, so one history entry, and the tree
/// selects the shown article however it was reached. Only a browser shows the history itself.
/// </summary>
public class DocumentationTreeTests
{
    [Fact]
    public async Task Each_click_navigates_once_to_the_clicked_article()
    {
        await using var page = new DocumentationPage();
        await page.Open("documentation/home", "home");

        foreach (var anchor in new[] { "combat-turns", "new-room-wizard", "picking-a-door", "home" })
        {
            page.Navigations.Clear();

            await page.Click(anchor);

            Assert.Equal([$"documentation/{anchor}"], page.Navigations);
            await page.Open($"documentation/{anchor}", anchor);
        }
    }

    [Fact]
    public async Task Clicking_the_shown_article_does_not_navigate()
    {
        await using var page = new DocumentationPage();
        await page.Open("documentation/combat-turns", "combat-turns");

        await page.Click("combat-turns");
        await page.Click("combat-turns");
        await page.Click("combat-turns");

        Assert.Empty(page.Navigations);
    }

    [Theory]
    // Back, Forward or a link in an article.
    [InlineData("documentation/combat-turns", "combat-turns", "combat-turns")]
    // The Documentation menu link.
    [InlineData("documentation", null, "home")]
    public async Task The_tree_follows_navigation_from_elsewhere(string path, string? slug, string shown)
    {
        await using var page = new DocumentationPage();
        await page.Open("documentation/home", "home");
        await page.Click("new-room-wizard");
        await page.Open("documentation/new-room-wizard", "new-room-wizard");

        await page.Open(path, slug);

        Assert.Equal([shown], await page.SelectedItems());

        page.Navigations.Clear();
        await page.Click("new-room-wizard");

        Assert.Equal(["documentation/new-room-wizard"], page.Navigations);
    }
}
