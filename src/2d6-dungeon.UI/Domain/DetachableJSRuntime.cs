using Microsoft.JSInterop;

namespace c5m._2d6Dungeon.UI.Domain;

/// <summary>
/// The browser as one component sees it. Once detached, calls do nothing: a component that has left
/// the screen, but is still waiting on something, no longer draws on the page that replaced it.
/// </summary>
internal sealed class DetachableJSRuntime(IJSRuntime browser) : IJSRuntime
{
    private bool detached;

    public void Detach() => detached = true;

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
        detached ? default : browser.InvokeAsync<TValue>(identifier, args);

    public ValueTask<TValue> InvokeAsync<TValue>(
        string identifier, CancellationToken cancellationToken, object?[]? args) =>
        detached ? default : browser.InvokeAsync<TValue>(identifier, cancellationToken, args);
}
