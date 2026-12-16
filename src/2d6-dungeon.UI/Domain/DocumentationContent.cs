using System.Text.RegularExpressions;
using Markdig;

namespace c5m._2d6Dungeon.UI.Domain;

public sealed record DocumentationArticle(string Anchor, string Title, string Html);

/// <summary>
/// The documentation articles, read from the markdown files embedded in this assembly so that
/// every host renders them without file-system access.
/// </summary>
public static class DocumentationContent
{
    private const string ResourcePrefix = "documentation/";
    private const string AssetRoot = "_content/2d6-dungeon.UI/";

    private static readonly MarkdownPipeline MarkdownPipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .Build();

    /// <summary>Every article: Home first, then by file name.</summary>
    public static IReadOnlyList<DocumentationArticle> Load()
    {
        var assembly = typeof(DocumentationContent).Assembly;

        var markdownFiles = assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (markdownFiles.Count == 0)
        {
            throw new InvalidOperationException($"No documentation content is embedded in '{assembly.GetName().Name}'.");
        }

        var home = markdownFiles.FirstOrDefault(name =>
            string.Equals(Path.GetFileName(name), "Home.md", StringComparison.OrdinalIgnoreCase));

        if (home is not null)
        {
            markdownFiles.Remove(home);
            markdownFiles.Insert(0, home);
        }

        // First pass: capture the anchors so wiki-style links can be rewritten to routed URLs.
        var anchorsByFile = markdownFiles.ToDictionary(
            file => file,
            file => Path.GetFileNameWithoutExtension(file).ToLowerInvariant());

        var articles = new List<DocumentationArticle>();

        foreach (var markdownFile in markdownFiles)
        {
            using var reader = new StreamReader(assembly.GetManifestResourceStream(markdownFile)!);
            var source = RewriteWikiLinks(reader.ReadToEnd(), anchorsByFile.Values);

            var html = Markdown.ToHtml(source, MarkdownPipeline);
            html = RewriteImages(html);

            articles.Add(new DocumentationArticle(anchorsByFile[markdownFile], GetTitle(html), html));
        }

        return articles;
    }

    private static string RewriteWikiLinks(string source, IEnumerable<string> knownAnchors)
    {
        var anchorSet = new HashSet<string>(knownAnchors, StringComparer.OrdinalIgnoreCase);

        return Regex.Replace(
            source,
            @"\]\((?<page>[A-Za-z][A-Za-z-]*)(?:\.md)?\)",
            match =>
            {
                var page = match.Groups["page"].Value.ToLowerInvariant();
                return anchorSet.Contains(page) ? $"](/documentation/{page})" : match.Value;
            });
    }

    // A relative image sits next to its article; one starting with "/" is relative to the library's wwwroot.
    private static string RewriteImages(string html)
    {
        return Regex.Replace(
            html,
            "src=\"(?!https?://|//)(?<root>/?)(?<image>[^\"]+)\"",
            match =>
            {
                var folder = match.Groups["root"].Length > 0 ? string.Empty : "documentation/";
                return $"src=\"{AssetRoot}{folder}{match.Groups["image"].Value}\"";
            });
    }

    private static string GetTitle(string html)
    {
        var titleMatch = Regex.Match(html, "<h1[^>]*>(?<title>.*?)</h1>");
        if (!titleMatch.Success)
        {
            return "Documentation";
        }

        var title = Regex.Replace(titleMatch.Groups["title"].Value, "<.*?>", string.Empty);

        // Markdig HTML-encodes characters like '&' in the heading; decode them here so the
        // title renders correctly when placed back into Razor components such as FluentTreeItem.
        return System.Net.WebUtility.HtmlDecode(title);
    }
}
