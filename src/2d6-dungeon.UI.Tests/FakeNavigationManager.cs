using Microsoft.AspNetCore.Components;

namespace c5m._2d6Dungeon.UI.Tests;

internal sealed class FakeNavigationManager : NavigationManager
{
    public FakeNavigationManager() => Initialize("http://localhost/", "http://localhost/");

    /// <summary>The paths a component asked to navigate to, relative to the base of the app.</summary>
    public List<string> Requests { get; } = [];

    public void MoveTo(string path) => Uri = BaseUri + path;

    protected override void NavigateToCore(string uri, bool forceLoad) => Requests.Add(uri.TrimStart('/'));
}
