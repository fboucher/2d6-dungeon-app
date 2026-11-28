using c5m._2d6Dungeon.UI.Components.Pages;

namespace c5m._2d6Dungeon.UI.Tests;

/// <summary>
/// An interactive router keeps the scroll position of the layout, so the documentation page asks
/// for it to be reset. These tests check when it asks; only a browser shows that the page moves.
/// </summary>
public class DocumentationScrollTests
{
    private const string Module = "./_content/2d6-dungeon.UI/Components/Pages/Documentation.razor.js";
    private const string ScrollToTop = "scrollContentToTop";

    [Fact]
    public async Task Opening_the_page_scrolls_to_the_top()
    {
        await using var page = new DocumentationPage();

        await page.Open("documentation/home", "home");

        Assert.Equal(1, page.Scrolls);
        Assert.Contains(Module, page.ImportedModules);
    }

    [Theory]
    [InlineData("documentation/creating-your-adventurer", "creating-your-adventurer")]
    // The Documentation menu link shows the Home article again, at another URL.
    [InlineData("documentation", null)]
    public async Task Navigating_to_an_article_scrolls_to_the_top(string path, string? slug)
    {
        await using var page = new DocumentationPage();
        await page.Open("documentation/home", "home");

        await page.Open(path, slug);

        Assert.Equal(2, page.Scrolls);
    }

    [Fact]
    public async Task Rendering_again_without_navigating_keeps_the_position()
    {
        await using var page = new DocumentationPage();
        await page.Open("documentation/home", "home");

        await page.Open("documentation/home", "home");

        Assert.Equal(1, page.Scrolls);
    }

    [Fact]
    public async Task A_url_with_a_fragment_keeps_its_own_position()
    {
        await using var page = new DocumentationPage();

        await page.Open("documentation/creating-your-adventurer#step-5-save-your-hero", "creating-your-adventurer");

        Assert.Equal(0, page.Scrolls);
    }

    [Fact]
    public void The_script_scrolls_the_container_of_the_main_layout()
    {
        var components = Path.Combine(UiSources.Library, "Components");

        var script = File.ReadAllText(Path.Combine(components, "Pages", "Documentation.razor.js"));
        var layout = File.ReadAllText(Path.Combine(components, "Layout", "MainLayout.razor"));

        Assert.Contains($"export function {ScrollToTop}()", script);
        Assert.Contains("'.body-content'", script);
        Assert.Contains("Class=\"body-content\"", layout);
    }
}
