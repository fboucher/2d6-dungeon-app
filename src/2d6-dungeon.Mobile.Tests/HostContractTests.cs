using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace c5m._2d6Dungeon.Mobile.Tests;

/// <summary>
/// What the ADRs and issue #284 require of the app and that a build of the web solution would not catch.
/// </summary>
public class HostContractTests
{
    private static readonly XDocument Project = XDocument.Load(Path.Combine(MobileSources.App, "2d6-dungeon.Mobile.csproj"));

    private static string Property(string name, string condition = "") => Assert.Single(Project.Descendants(name),
        element => (element.Attribute("Condition")?.Value ?? string.Empty).Contains(condition)).Value;

    [Fact]
    public void The_app_is_named_and_identified_as_decided()
    {
        Assert.Equal("2D6 Dungeon", Property("ApplicationTitle"));
        Assert.Equal("com.fboucher.dungeon2d6", Property("ApplicationId"));
        Assert.Equal("31.0", Property("SupportedOSPlatformVersion", "'android'"));
    }

    // Saves are serialized by reflection: full trimming loses members without a build error (ADR 0001).
    [Fact]
    public void Nothing_lets_the_trimmer_take_the_serialized_types_apart()
    {
        Assert.Equal("partial", Property("TrimMode"));

        foreach (var name in new[] { "2d6-dungeon.Core", "2d6-dungeon.Storage.Sql", "2d6-dungeon.Mobile" })
        {
            var project = XDocument.Load(Path.Combine(MobileSources.SourceRoot, name, name + ".csproj"));

            Assert.DoesNotContain(project.Descendants(), element => element.Name.LocalName is
                "IsTrimmable" or "IsAotCompatible" or "PublishAot" or "JsonSerializerIsReflectionEnabledByDefault");
        }
    }

    [Fact]
    public void The_web_solution_builds_without_the_app()
    {
        var filter = File.ReadAllText(Path.Combine(MobileSources.SourceRoot, "2d6-dungeon-web.slnf"));
        var solution = File.ReadAllText(Path.Combine(MobileSources.SourceRoot, "2d6-dungeon-client.sln"));

        Assert.Contains(@"2d6-dungeon.Mobile\\2d6-dungeon.Mobile.csproj", solution.Replace(@"\", @"\\"));
        Assert.DoesNotContain("2d6-dungeon.Mobile.csproj", filter);
        Assert.Contains("2d6-dungeon.Mobile.Tests.csproj", filter);

        var referencing = Directory.EnumerateFiles(MobileSources.SourceRoot, "*.csproj", SearchOption.AllDirectories)
            .Where(file => File.ReadAllText(file).Contains("2d6-dungeon.Mobile.csproj"));
        Assert.Empty(referencing);
    }

    [Fact]
    public void The_icon_and_splash_screen_are_made_from_the_logo()
    {
        var images = Project.Descendants("MauiIcon").Concat(Project.Descendants("MauiSplashScreen")).ToList();
        var files = images
            .SelectMany(image => new[] { image.Attribute("Include")?.Value, image.Attribute("ForegroundFile")?.Value })
            .OfType<string>()
            .Select(file => Path.GetFullPath(Path.Combine(MobileSources.App, file.Replace('\\', Path.DirectorySeparatorChar))))
            .ToList();

        Assert.Equal(3, files.Count);
        Assert.All(files, file => Assert.True(File.Exists(file), file));
        Assert.EndsWith("logo-with-name.png", Assert.Single(Project.Descendants("MauiSplashScreen")).Attribute("Include")!.Value);
    }

    [Fact]
    public void The_web_view_shows_the_shared_routes_inside_the_safe_area()
    {
        var page = XDocument.Parse(MobileSources.Read("MainPage.xaml"));

        Assert.Equal("All", page.Root!.Attribute("SafeAreaEdges")?.Value);

        var roots = page.Descendants()
            .Where(element => element.Name.LocalName == "RootComponent")
            .Select(root => (root.Attribute("Selector")!.Value, root.Attribute("ComponentType")!.Value));
        Assert.Equal([("#app", "{x:Type ui:Routes}"), ("head::after", "{x:Type web:HeadOutlet}")], roots);
    }

    // A Release build trims the constructor of a framework component that only XAML names.
    [Fact]
    public void The_head_outlet_survives_trimming()
    {
        Assert.Contains("[DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(HeadOutlet))]",
            MobileSources.Read("MainPage.xaml.cs"));
    }

    [Fact]
    public void The_app_is_locked_to_landscape()
    {
        Assert.Contains("ScreenOrientation = ScreenOrientation.SensorLandscape",
            MobileSources.Read("Platforms", "Android", "MainActivity.cs"));

        // Android 16 ignores the lock on tablets without this
        var manifest = XDocument.Parse(MobileSources.Read("Platforms", "Android", "AndroidManifest.xml"));
        XNamespace android = "http://schemas.android.com/apk/res/android";
        var property = Assert.Single(manifest.Descendants("property"),
            element => element.Attribute(android + "name")!.Value == "android.window.PROPERTY_COMPAT_ALLOW_RESTRICTED_RESIZABILITY");
        Assert.Equal("true", property.Attribute(android + "value")!.Value);
    }

    [Fact]
    public void The_host_page_loads_only_files_that_exist()
    {
        var page = MobileSources.Read("wwwroot", "index.html");
        var references = Regex.Matches(page, "(?:src|href)=\"(?<url>[^\"]+)\"")
            .Select(match => match.Groups["url"].Value)
            .Where(url => url != "/" && !url.StartsWith("data:", StringComparison.Ordinal))
            .ToList();
        const string library = "_content/2d6-dungeon.UI/";

        Assert.Contains("<base href=\"/\" />", page);
        Assert.Contains("name=\"viewport\"", page);
        Assert.DoesNotContain(references, url => url.StartsWith('/'));
        foreach (var required in new[]
        {
            library + "app.css", library + "scripts/canvasTools.js", library + "scripts/diceAnimation.js",
            "2d6-dungeon.Mobile.styles.css", "_framework/blazor.webview.js",
            "_content/Microsoft.FluentUI.AspNetCore.Components/js/loading-theme.js",
        })
        {
            Assert.Contains(required, references);
        }

        var libraryFiles = references.Where(url => url.StartsWith(library, StringComparison.Ordinal))
            .Select(url => Path.Combine(MobileSources.SourceRoot, "2d6-dungeon.UI", "wwwroot", url[library.Length..]));
        var ownFiles = references.Where(url => url.EndsWith(".js", StringComparison.Ordinal) && !url.StartsWith('_'))
            .Select(url => Path.Combine(MobileSources.WebRoot, url));
        Assert.All(libraryFiles.Concat(ownFiles), file => Assert.True(File.Exists(file), file));

        // The app starts Blazor itself, and startup.js asks whether the script before it could be read
        Assert.Contains("<script src=\"_framework/blazor.webview.js\" autostart=\"false\"></script>", page);
        Assert.True(references.IndexOf("startup.js") == references.IndexOf("_framework/blazor.webview.js") + 1);
        Assert.Contains("fluentEchoes.js", references);
        Assert.Contains("<loading-theme storage-name=\"theme\">", page);
    }

    // A release signed with another key, or not newer, cannot be installed over the one before (#286).
    [Fact]
    public void Releases_can_be_installed_over_each_other()
    {
        Assert.Contains("_VersionMajor", Property("ApplicationVersion"));
        Assert.Equal("env:ANDROID_KEYSTORE_PASSWORD", Property("AndroidSigningKeyPass"));
        Assert.Equal("env:ANDROID_KEYSTORE_PASSWORD", Property("AndroidSigningStorePass"));

        var workflow = File.ReadAllText(Path.Combine(
            MobileSources.SourceRoot, "..", ".github", "workflows", "build-android-apk.yml"));
        var release = workflow[workflow.IndexOf("\n  release:", StringComparison.Ordinal)..];

        // Only a pushed tag with a release-signed APK reaches the job that may write.
        Assert.Contains("github.event_name == 'push' && startsWith(github.ref, 'refs/tags/v') "
            + "&& needs.build-apk.outputs.signing == 'release'", release);
        Assert.Single(Regex.Matches(workflow, "contents: write"));
        Assert.Contains("contents: write", release);

        var compileCheck = workflow[workflow.IndexOf("\n  compile-check:", StringComparison.Ordinal)
            ..workflow.IndexOf("\n  build-apk:", StringComparison.Ordinal)];
        Assert.DoesNotContain("secrets.", compileCheck);
    }

    // In BlazorWebView a page carrying this attribute renders "Not found" (ADR 0002).
    [Fact]
    public void The_app_has_its_own_about_page_that_stays_routable()
    {
        var about = MobileSources.Read("Pages", "About.razor");

        Assert.Contains("@page \"/about\"", about);
        Assert.Contains("<AboutContent>", about);
        Assert.All(Directory.EnumerateFiles(MobileSources.App, "*.razor", SearchOption.AllDirectories),
            file => Assert.DoesNotContain("@attribute [ExcludeFromInteractiveRouting]", File.ReadAllText(file)));
    }
}
