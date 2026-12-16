using c5m._2d6Dungeon.UI.Components.Pages;
using c5m._2d6Dungeon.UI.Domain;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;
using Microsoft.JSInterop;

namespace c5m._2d6Dungeon.UI.Tests;

// The renderer of the tests and the frames it renders are meant for the framework.
#pragma warning disable BL0006

/// <summary>
/// The documentation page, kept alive across navigations as an interactive router keeps it, with
/// fakes for the navigation manager, the scripts and the selection state of the browser's tree.
/// </summary>
internal sealed class DocumentationPage : IAsyncDisposable
{
    private static readonly HashSet<string> Anchors =
        DocumentationContent.Load().Select(article => article.Anchor).ToHashSet();

    private readonly FakeJSRuntime js = new();
    private readonly FakeNavigationManager navigation = new();
    private readonly ServiceProvider services;
    private readonly TestRenderer renderer;
    // Per tree item component: the selected attribute last rendered, and what the browser shows.
    private readonly Dictionary<int, (bool Rendered, bool Selected)> browser = new();
    private int? componentId;

    public DocumentationPage()
    {
        var collection = new ServiceCollection();
        collection.AddFluentUIComponents();
        collection.AddSingleton<IJSRuntime>(js);
        collection.AddSingleton<NavigationManager>(navigation);
        services = collection.BuildServiceProvider();
        renderer = new TestRenderer(services);
    }

    public int Scrolls => js.Calls.Count(call => call == "scrollContentToTop");

    public IReadOnlyList<string> ImportedModules => js.ImportedModules;

    /// <summary>The paths the page asked to navigate to, relative to the base of the app.</summary>
    public List<string> Navigations => navigation.Requests;

    public Task Open(string path, string? slug)
    {
        navigation.MoveTo(path);

        return renderer.Dispatcher.InvokeAsync(async () =>
        {
            componentId ??= renderer.Attach(typeof(Documentation));
            await renderer.Render(componentId.Value, ParameterView.FromDictionary(
                new Dictionary<string, object?> { [nameof(Documentation.Slug)] = slug }));
            ShowRenderedSelection();
        });
    }

    /// <summary>The articles whose tree item is selected in the browser.</summary>
    public Task<string[]> SelectedItems() => renderer.Dispatcher.InvokeAsync(() =>
        ShowRenderedSelection()
            .Where(item => browser[item.ComponentId].Selected)
            .Select(item => item.Id)
            .ToArray());

    /// <summary>
    /// Clicks a tree item and raises the events of the Fluent tree: the item that loses the selection
    /// reports first, then the clicked one. Clicking the selected item deselects it.
    /// </summary>
    public Task Click(string anchor) => renderer.Dispatcher.InvokeAsync(async () =>
    {
        var items = ShowRenderedSelection();
        var clicked = items.Single(item => item.Id == anchor);

        if (browser[clicked.ComponentId].Selected)
        {
            await Report(anchor, selected: false);
            return;
        }

        foreach (var other in items.Where(item => browser[item.ComponentId].Selected))
        {
            await Report(other.Id, selected: false);
        }

        await Report(anchor, selected: true);
    });

    public async ValueTask DisposeAsync()
    {
        await renderer.DisposeAsync();
        await services.DisposeAsync();
    }

    private async Task Report(string anchor, bool selected)
    {
        // Read again: an earlier event may have rendered the tree with new event handlers.
        var item = ShowRenderedSelection().Single(candidate => candidate.Id == anchor);
        browser[item.ComponentId] = (browser[item.ComponentId].Rendered, selected);

        await renderer.DispatchEventAsync(
            item.SelectedChangeHandler, null, new TreeChangeEventArgs { AffectedId = anchor, Selected = selected });
    }

    // As in a browser, a new element or a changed attribute sets the selection; otherwise it stays.
    private List<TreeItem> ShowRenderedSelection()
    {
        var items = ArticleItems(componentId!.Value).ToList();

        foreach (var item in items)
        {
            if (!browser.TryGetValue(item.ComponentId, out var state) || state.Rendered != item.SelectedAttribute)
            {
                browser[item.ComponentId] = (item.SelectedAttribute, item.SelectedAttribute);
            }
        }

        return items;
    }

    private sealed record TreeItem(int ComponentId, string Id, bool SelectedAttribute, ulong SelectedChangeHandler);

    /// <summary>The rendered tree items that stand for an article, not for a section.</summary>
    private IEnumerable<TreeItem> ArticleItems(int componentId)
    {
        var frames = renderer.Frames(componentId);

        for (var index = 0; index < frames.Length; index++)
        {
            var frame = frames[index];

            if (frame.FrameType == RenderTreeFrameType.Component)
            {
                foreach (var item in ArticleItems(frame.ComponentId))
                {
                    yield return item;
                }
            }
            else if (frame.FrameType == RenderTreeFrameType.Element && frame.ElementName == "fluent-tree-item")
            {
                var attributes = frames.Skip(index + 1)
                    .TakeWhile(next => next.FrameType == RenderTreeFrameType.Attribute)
                    .ToDictionary(next => next.AttributeName);

                var id = (string)attributes["id"].AttributeValue;

                if (Anchors.Contains(id))
                {
                    yield return new TreeItem(
                        componentId,
                        id,
                        attributes.TryGetValue("selected", out var selected) && selected.AttributeValue is not false,
                        attributes["onselectedchange"].AttributeEventHandlerId);
                }
            }
        }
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
