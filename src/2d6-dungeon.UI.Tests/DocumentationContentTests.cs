using System.Text.RegularExpressions;
using c5m._2d6Dungeon.UI.Domain;

namespace c5m._2d6Dungeon.UI.Tests;

public class DocumentationContentTests
{
    private static readonly IReadOnlyList<DocumentationArticle> Articles = DocumentationContent.Load();

    private static List<string> Values(string pattern) => Articles
        .SelectMany(article => Regex.Matches(article.Html, pattern))
        .Select(match => match.Groups[1].Value)
        .ToList();

    [Fact]
    public void Every_markdown_file_is_embedded_with_Home_first_then_by_file_name()
    {
        var expected = Directory.EnumerateFiles(Path.Combine(UiSources.WebRoot, "documentation"), "*.md")
            .Select(file => Path.GetFileNameWithoutExtension(file))
            .OrderBy(name => !name.Equals("Home", StringComparison.OrdinalIgnoreCase))
            .ThenBy(name => name + ".md", StringComparer.OrdinalIgnoreCase)
            .Select(name => name.ToLowerInvariant());

        Assert.Equal(expected, Articles.Select(article => article.Anchor));
        Assert.Equal("home", Articles[0].Anchor);
    }

    [Fact]
    public void Every_article_takes_its_title_from_its_heading()
    {
        Assert.All(Articles, article =>
        {
            Assert.NotEqual("Documentation", article.Title);
            Assert.DoesNotContain("<", article.Title);
            Assert.DoesNotContain("&amp;", article.Title);
        });
    }

    [Fact]
    public void Images_are_served_from_the_library_and_exist()
    {
        var sources = Values("<img[^>]* src=\"([^\"]+)\"");

        Assert.NotEmpty(sources);
        Assert.All(sources, source =>
        {
            Assert.StartsWith("_content/2d6-dungeon.UI/", source);
            var path = source["_content/2d6-dungeon.UI/".Length..];
            Assert.True(File.Exists(Path.Combine(UiSources.WebRoot, path)), source);
        });
    }

    [Fact]
    public void A_relative_image_and_a_root_relative_image_are_both_rewritten()
    {
        var home = Articles[0].Html;

        Assert.Contains("src=\"_content/2d6-dungeon.UI/documentation/01-home.png\"", home);
        Assert.Contains("src=\"_content/2d6-dungeon.UI/images/logo-with-name-transparent.png\"", home);
    }

    [Fact]
    public void Links_between_articles_are_routes_to_known_articles()
    {
        var links = Values("<a href=\"([^\"]+)\"").Where(link => !link.Contains("://")).ToList();
        var anchors = Articles.Select(article => article.Anchor).ToHashSet();

        Assert.NotEmpty(links);
        Assert.All(links.Where(link => !link.StartsWith('#')), link =>
        {
            Assert.StartsWith("/documentation/", link);
            Assert.Contains(link["/documentation/".Length..], anchors);
        });
    }
}
