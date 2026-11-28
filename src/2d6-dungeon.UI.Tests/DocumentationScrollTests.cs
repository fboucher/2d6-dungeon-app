using System.Runtime.ExceptionServices;
using c5m._2d6Dungeon.UI.Components.Pages;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.FluentUI.AspNetCore.Components;
using Microsoft.JSInterop;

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
        await using var page = new PageUnderTest();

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
        await using var page = new PageUnderTest();
        await page.Open("documentation/home", "home");

        await page.Open(path, slug);

        Assert.Equal(2, page.Scrolls);
    }

    [Fact]
    public async Task Rendering_again_without_navigating_keeps_the_position()
    {
        await using var page = new PageUnderTest();
        await page.Open("documentation/home", "home");

        await page.Open("documentation/home", "home");

        Assert.Equal(1, page.Scrolls);
    }

    [Fact]
    public async Task A_url_with_a_fragment_keeps_its_own_position()
    {
        await using var page = new PageUnderTest();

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

    private sealed class PageUnderTest : IAsyncDisposable
    {
        private readonly FakeJSRuntime js = new();
        private readonly FakeNavigationManager navigation = new();
        private readonly ServiceProvider services;
        private readonly TestRenderer renderer;
        private int? componentId;

        public PageUnderTest()
        {
            var collection = new ServiceCollection();
            collection.AddFluentUIComponents();
            collection.AddSingleton<IJSRuntime>(js);
            collection.AddSingleton<NavigationManager>(navigation);
            services = collection.BuildServiceProvider();
            renderer = new TestRenderer(services);
        }

        public int Scrolls => js.Calls.Count(call => call == ScrollToTop);

        public IReadOnlyList<string> ImportedModules => js.ImportedModules;

        public Task Open(string path, string? slug)
        {
            navigation.MoveTo(path);

            return renderer.Dispatcher.InvokeAsync(() =>
            {
                componentId ??= renderer.Attach(typeof(Documentation));
                return renderer.Render(componentId.Value, ParameterView.FromDictionary(
                    new Dictionary<string, object?> { [nameof(Documentation.Slug)] = slug }));
            });
        }

        public async ValueTask DisposeAsync()
        {
            await renderer.DisposeAsync();
            await services.DisposeAsync();
        }
    }

    // The base renderer is meant for the framework; a test-only subclass avoids a testing package.
#pragma warning disable BL0006
    /// <summary>Runs the component life cycle, including OnAfterRender, without a browser.</summary>
    private sealed class TestRenderer(IServiceProvider services)
        : Microsoft.AspNetCore.Components.RenderTree.Renderer(services, NullLoggerFactory.Instance)
    {
        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

        public int Attach(Type component) => AssignRootComponentId(InstantiateComponent(component));

        public Task Render(int componentId, ParameterView parameters) =>
            RenderRootComponentAsync(componentId, parameters);

        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) => Task.CompletedTask;

        protected override void HandleException(Exception exception) =>
            ExceptionDispatchInfo.Capture(exception).Throw();
    }

#pragma warning restore BL0006

    private sealed class FakeNavigationManager : NavigationManager
    {
        public FakeNavigationManager() => Initialize("http://localhost/", "http://localhost/");

        public void MoveTo(string path) => Uri = BaseUri + path;

        protected override void NavigateToCore(string uri, bool forceLoad) => throw new NotSupportedException();
    }

    private sealed class FakeJSRuntime : IJSRuntime, IJSObjectReference
    {
        public List<string> Calls { get; } = [];

        public List<string> ImportedModules { get; } = [];

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            Calls.Add(identifier);

            if (identifier == "import")
            {
                ImportedModules.Add((string)args![0]!);
                return ValueTask.FromResult((TValue)(object)this);
            }

            return ValueTask.FromResult(default(TValue)!);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(
            string identifier, CancellationToken cancellationToken, object?[]? args) =>
            InvokeAsync<TValue>(identifier, args);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
