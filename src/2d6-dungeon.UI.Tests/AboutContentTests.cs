using c5m._2d6Dungeon.UI.Components.Shared;
using Microsoft.AspNetCore.Components;

namespace c5m._2d6Dungeon.UI.Tests;

/// <summary>The one part of the About page that differs between hosts.</summary>
public class AboutContentTests
{
    [Fact]
    public async Task Without_an_edition_it_describes_the_hosted_web_demo()
    {
        await using var about = new ComponentHost<AboutContent>();

        await about.Render();

        var page = await about.Markup();
        Assert.Contains("Beta demo", page);
        Assert.Contains("This hosted version is a beta demo", page);
        Assert.Contains("Get in touch", page);
    }

    [Fact]
    public async Task A_hosts_edition_replaces_what_is_said_about_the_web_demo()
    {
        await using var about = new ComponentHost<AboutContent>();
        RenderFragment edition = builder => builder.AddMarkupContent(0, "<h2>Another edition</h2>");

        await about.Render((nameof(AboutContent.Edition), edition));

        var page = await about.Markup();
        Assert.Contains("Another edition", page);
        Assert.DoesNotContain("hosted version", page);
        Assert.DoesNotContain("Beta demo", page);
        Assert.Contains("Get in touch", page);
    }
}
