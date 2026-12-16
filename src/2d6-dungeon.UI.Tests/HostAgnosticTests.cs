using System.Reflection;
using c5m._2d6Dungeon.UI.Components;
using Microsoft.AspNetCore.Components;

namespace c5m._2d6Dungeon.UI.Tests;

/// <summary>
/// The rules that keep the library usable by every host (docs/adr/0002-shared-ui-library.md).
/// A MAUI build would not catch most of them: they fail only when the page is opened.
/// </summary>
public class HostAgnosticTests
{
    private static readonly Assembly Library = typeof(Routes).Assembly;

    private static IEnumerable<Type> Components =>
        Library.GetTypes().Where(type => typeof(IComponent).IsAssignableFrom(type) && !type.IsAbstract);

    [Fact]
    public void No_component_sets_a_render_mode()
    {
        Assert.NotEmpty(Components);
        Assert.Empty(Components
            .Where(type => type.GetCustomAttributes(inherit: true).OfType<RenderModeAttribute>().Any())
            .Select(type => type.FullName));
    }

    // In BlazorWebView a page carrying this attribute renders "Not found".
    [Fact]
    public void No_component_opts_out_of_interactive_routing()
    {
        Assert.Empty(Components
            .Where(type => type.IsDefined(typeof(ExcludeFromInteractiveRoutingAttribute), inherit: true))
            .Select(type => type.FullName));
    }

    // @rendermode on a child component is not an attribute of any type, so read the markup.
    [Fact]
    public void No_markup_uses_the_rendermode_directive()
    {
        var files = UiSources.Files("2d6-dungeon.UI", ".razor").ToList();

        Assert.NotEmpty(files);
        Assert.DoesNotContain(files, file => File.ReadAllText(file).Contains("@rendermode"));
    }

    [Fact]
    public void About_is_a_page_of_each_host_and_not_of_the_library()
    {
        var routes = Components
            .SelectMany(type => type.GetCustomAttributes<RouteAttribute>())
            .Select(route => route.Template)
            .ToList();

        Assert.Contains("/documentation", routes);
        Assert.DoesNotContain("/about", routes, StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("/Error", routes, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_library_depends_on_no_server_host_or_storage_assembly()
    {
        string[] forbidden =
        [
            "Microsoft.AspNetCore.Hosting", "Microsoft.AspNetCore.Http", "Microsoft.AspNetCore.Components.Server",
            "Microsoft.AspNetCore.Components.Endpoints", "Microsoft.Extensions.Hosting", "ServiceDefaults",
            "2d6-dungeon.Storage",
        ];

        var references = Library.GetReferencedAssemblies().Select(assembly => assembly.Name!).ToList();

        Assert.Contains("2d6-dungeon.Core", references);
        Assert.DoesNotContain(references,
            name => forbidden.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)));

        var project = File.ReadAllText(Path.Combine(UiSources.Library, "2d6-dungeon.UI.csproj"));
        Assert.DoesNotContain("<FrameworkReference", project);
    }
}
