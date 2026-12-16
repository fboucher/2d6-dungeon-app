using c5m._2d6Dungeon.UI.Files;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.FluentUI.AspNetCore.Components;
using Microsoft.JSInterop;

namespace c5m._2d6Dungeon.UI.Tests;

// Reading render tree frames is meant for the framework, as the renderer of the tests is.
#pragma warning disable BL0006

/// <summary>
/// One component, kept alive while its parameters change as an interactive router keeps a page,
/// with fakes for the scripts and the data service.
/// </summary>
internal sealed class ComponentHost<TComponent> : IAsyncDisposable where TComponent : IComponent
{
    private readonly ServiceProvider services;
    private readonly TestRenderer renderer;
    private int? componentId;

    public ComponentHost()
    {
        var collection = new ServiceCollection();
        collection.AddFluentUIComponents();
        collection.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        collection.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        collection.AddSingleton<IJSRuntime>(Scripts);
        collection.AddSingleton<NavigationManager>(new FakeNavigationManager());
        collection.AddSingleton<ID6Service>(Data);
        collection.AddSingleton<IFileExchange>(Files);
        collection.AddSingleton<ISaveImporter>(Importer);
        services = collection.BuildServiceProvider();
        renderer = new TestRenderer(services);

        // Stands for the dialog provider of the layout: dialogs are recorded and stay open.
        var dialogs = (DialogService)services.GetRequiredService<IDialogService>();
        dialogs.OnShowAsync += (dialog, _, parameters, _) =>
        {
            Dialogs.Add(parameters.Title);
            return Task.FromResult(dialog);
        };

        // Stands for the toast provider of the layout: toasts are recorded.
        var toasts = (ToastService)services.GetRequiredService<IToastService>();
        toasts.OnShow += (_, parameters, _) => Toasts.Add((parameters.Intent, parameters.Title));
    }

    /// <summary>The intent and text of the toasts the component showed.</summary>
    public List<(ToastIntent? Intent, string? Text)> Toasts { get; } = [];

    /// <summary>The titles of the dialogs the component opened.</summary>
    public List<string?> Dialogs { get; } = [];

    public FakeScripts Scripts { get; } = new();

    public FakeD6Service Data { get; } = new();

    public FakeFileExchange Files { get; } = new();

    public IServiceProvider Services => services;

    /// <summary>Whether a click on the element with this class stops there, as the row of a grid must not see it.</summary>
    public Task<bool> StopsClicks(string cssClass) => renderer.Dispatcher.InvokeAsync(() =>
        Elements("span").Any(attributes =>
            attributes.TryGetValue("class", out var value) && Equals(value.AttributeValue, cssClass)
            && attributes.ContainsKey("__internal_stopPropagation_onclick")));

    /// <summary>Whether a button has this title.</summary>
    public Task<bool> HasButton(string title) => renderer.Dispatcher.InvokeAsync(() =>
        Elements("fluent-button").Any(attributes =>
            attributes.TryGetValue("title", out var value) && Equals(value.AttributeValue, title)));

    public FakeSaveImporter Importer { get; } = new();

    /// <summary>Gives the component its parameters; completes when nothing is left to load.</summary>
    public Task Render(params (string Name, object? Value)[] parameters) => renderer.Dispatcher.InvokeAsync(() =>
    {
        componentId ??= renderer.Attach(typeof(TComponent));

        return renderer.Render(componentId.Value, ParameterView.FromDictionary(
            parameters.ToDictionary(parameter => parameter.Name, parameter => parameter.Value)));
    });

    /// <summary>Takes the component off the screen, which disposes it.</summary>
    public Task Remove() => renderer.Dispatcher.InvokeAsync(() => renderer.Remove(componentId!.Value));

    /// <summary>Runs on the renderer, after what the components have queued there.</summary>
    public Task Invoke(Func<Task> action) => renderer.Dispatcher.InvokeAsync(action);

    /// <summary>The components of a type that are on the screen.</summary>
    public Task<List<T>> Components<T>() => renderer.Dispatcher.InvokeAsync(() =>
        Walk(componentId!.Value)
            .Where(node => node.Frames[node.Index].FrameType == RenderTreeFrameType.Component)
            .Select(node => node.Frames[node.Index].Component)
            .OfType<T>()
            .ToList());

    /// <summary>The values of the elements of a name that have one, in the order of the page.</summary>
    public Task<List<string>> Values(string element) => renderer.Dispatcher.InvokeAsync(() =>
        Elements(element)
            .Where(attributes => attributes.ContainsKey("value"))
            .Select(attributes => attributes["value"].AttributeValue?.ToString() ?? string.Empty)
            .ToList());

    /// <summary>The value of one attribute of each element of a name that has it, in the order of the page.</summary>
    public Task<List<string>> Attributes(string element, string attribute) => renderer.Dispatcher.InvokeAsync(() =>
        Elements(element)
            .Where(attributes => attributes.ContainsKey(attribute))
            .Select(attributes => attributes[attribute].AttributeValue?.ToString() ?? string.Empty)
            .ToList());

    /// <summary>How many elements of a name are on the screen.</summary>
    public Task<int> Count(string element) => renderer.Dispatcher.InvokeAsync(() => Elements(element).Count);

    /// <summary>The text and static markup on the screen, in the order of the page.</summary>
    public Task<string> Markup() => renderer.Dispatcher.InvokeAsync(() => string.Concat(
        Walk(componentId!.Value)
            .Select(node => node.Frames[node.Index])
            .Select(frame => frame.FrameType switch
            {
                RenderTreeFrameType.Text => frame.TextContent,
                RenderTreeFrameType.Markup => frame.MarkupContent,
                _ => string.Empty,
            })));

    /// <summary>Types over the value of an element, and reports it as a browser does.</summary>
    public Task Type(string element, string current, string text) => renderer.Dispatcher.InvokeAsync(() =>
    {
        var target = Elements(element).Single(attributes =>
            attributes.TryGetValue("value", out var value) && Equals(value.AttributeValue, current));

        return renderer.DispatchEventAsync(
            target["onchange"].AttributeEventHandlerId, null, new ChangeEventArgs { Value = text });
    });

    /// <summary>Clicks the first button of the page.</summary>
    public Task ClickFirstButton() => renderer.Dispatcher.InvokeAsync(() =>
        renderer.DispatchEventAsync(
            Elements("fluent-button").First()["onclick"].AttributeEventHandlerId, null, new MouseEventArgs()));

    /// <summary>Clicks the button that has this title.</summary>
    public Task Click(string title) => renderer.Dispatcher.InvokeAsync(() =>
    {
        var button = Elements("fluent-button").Single(attributes =>
            attributes.TryGetValue("title", out var value) && Equals(value.AttributeValue, title));

        return renderer.DispatchEventAsync(button["onclick"].AttributeEventHandlerId, null, new MouseEventArgs());
    });

    public async ValueTask DisposeAsync()
    {
        await renderer.DisposeAsync();
        await services.DisposeAsync();
    }

    private List<Dictionary<string, RenderTreeFrame>> Elements(string name) => Walk(componentId!.Value)
        .Where(node => node.Frames[node.Index].FrameType == RenderTreeFrameType.Element
                       && node.Frames[node.Index].ElementName == name)
        .Select(node => node.Frames.Skip(node.Index + 1)
            .TakeWhile(next => next.FrameType == RenderTreeFrameType.Attribute)
            .ToDictionary(next => next.AttributeName))
        .ToList();

    private IEnumerable<(RenderTreeFrame[] Frames, int Index)> Walk(int id)
    {
        var frames = renderer.Frames(id);

        for (var index = 0; index < frames.Length; index++)
        {
            yield return (frames, index);

            if (frames[index].FrameType == RenderTreeFrameType.Component)
            {
                foreach (var node in Walk(frames[index].ComponentId))
                {
                    yield return node;
                }
            }
        }
    }
}

#pragma warning restore BL0006

/// <summary>Records the calls to the browser; a call can be held back until the test lets it go.</summary>
internal sealed class FakeScripts : IJSRuntime, IJSObjectReference
{
    private (string Identifier, TaskCompletionSource Gate)? held;

    public List<(string Identifier, object?[] Args)> Calls { get; } = [];

    /// <summary>When set, every call fails as it does once the circuit is gone.</summary>
    public bool Disconnected { get; set; }

    /// <summary>Holds back the next call of this name until the returned source completes.</summary>
    public TaskCompletionSource HoldNext(string identifier)
    {
        // Completing the source runs the waiting caller on, so a test sees what it does next.
        var gate = new TaskCompletionSource();
        held = (identifier, gate);
        return gate;
    }

    public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        if (Disconnected)
        {
            throw new JSDisconnectedException("The circuit has disconnected.");
        }

        Calls.Add((identifier, args ?? []));

        if (identifier == "import")
        {
            return (TValue)(object)this;
        }

        if (held is { } wait && wait.Identifier == identifier)
        {
            held = null;
            await wait.Gate.Task;
        }

        return default!;
    }

    public ValueTask<TValue> InvokeAsync<TValue>(
        string identifier, CancellationToken cancellationToken, object?[]? args) =>
        InvokeAsync<TValue>(identifier, args);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
