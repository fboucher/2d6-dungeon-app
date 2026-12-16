using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.FluentUI.AspNetCore.Components;
using About = c5m._2d6Dungeon.Mobile.Tests.Pages.About;

namespace c5m._2d6Dungeon.Mobile.Tests;

/// <summary>What the app's About page says about itself: wording approved by Frank (#284).</summary>
public class AboutPageTests
{
    [Fact]
    public async Task It_describes_the_offline_beta_in_the_approved_words()
    {
        var cards = Regex.Matches(await Render(), "<fluent-card[^>]*>(.*?)</fluent-card>", RegexOptions.Singleline);

        // The edition is the card between "What is this?" and "Get in touch".
        Assert.Equal(3, cards.Count);
        Assert.Equal(
            [
                "h2: Offline beta",
                "p: This app is a beta. It plays without a network connection; only the links to websites need one.",
                "p: Your adventurers and adventures are stored on this device. Uninstalling the app or clearing its data "
                    + "removes them from the device. If Android backup is on, they may be restored when you reinstall the app. "
                    + "What you type in Notes and Journal is kept when the adventure is saved.",
            ],
            Blocks(cards[1].Groups[1].Value));
    }

    private static async Task<string> Render()
    {
        var collection = new ServiceCollection();
        collection.AddFluentUIComponents();
        collection.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        collection.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        await using var services = collection.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);

        return await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<About>()).ToHtmlString());
    }

    /// <summary>The headings and paragraphs, with their text as a reader sees it.</summary>
    private static IEnumerable<string> Blocks(string html) =>
        Regex.Matches(html, @"<(h\d|p)\b[^>]*>(.*?)</\1>", RegexOptions.Singleline)
            .Select(block => $"{block.Groups[1].Value}: {Text(block.Groups[2].Value)}");

    private static string Text(string html) =>
        Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", string.Empty)), @"\s+", " ").Trim();
}
