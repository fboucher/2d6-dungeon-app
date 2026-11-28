using System.Runtime.ExceptionServices;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.Extensions.Logging.Abstractions;

namespace c5m._2d6Dungeon.UI.Tests;

// The base renderer and its frames are meant for the framework; a test-only subclass avoids a testing package.
#pragma warning disable BL0006

/// <summary>Runs the component life cycle, including OnAfterRender, without a browser.</summary>
internal sealed class TestRenderer(IServiceProvider services)
    : Microsoft.AspNetCore.Components.RenderTree.Renderer(services, NullLoggerFactory.Instance)
{
    public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

    public int Attach(Type component) => AssignRootComponentId(InstantiateComponent(component));

    public Task Render(int componentId, ParameterView parameters) =>
        RenderRootComponentAsync(componentId, parameters);

    public void Remove(int componentId) => RemoveRootComponent(componentId);

    /// <summary>The frames a component rendered; a child component is one frame of them.</summary>
    public RenderTreeFrame[] Frames(int componentId)
    {
        var range = GetCurrentRenderTreeFrames(componentId);

        return range.Array.Take(range.Count).ToArray();
    }

    protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) => Task.CompletedTask;

    protected override void HandleException(Exception exception) =>
        ExceptionDispatchInfo.Capture(exception).Throw();
}

#pragma warning restore BL0006
