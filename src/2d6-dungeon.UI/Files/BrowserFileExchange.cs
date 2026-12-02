using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.JSInterop;

namespace c5m._2d6Dungeon.UI.Files;

/// <summary>
/// The browser as a host: a save is a download. Choosing a file to import is not done from code: a click that
/// reaches the browser after a round trip to a Blazor Server circuit may have lost the browser's permission to open
/// a file chooser, so the pages show a real file input instead (<see cref="CanPickFromCode"/> is false).
/// </summary>
public sealed class BrowserFileExchange(IJSRuntime js) : IFileExchange
{
    private const string Module = "./_content/2d6-dungeon.UI/scripts/fileExchange.js";

    public bool CanPickFromCode => false;

    public async Task<FileSaveResult> SaveAsync(string fileName, string contentType, byte[] bytes)
    {
        try
        {
            await using var module = await js.InvokeAsync<IJSObjectReference>("import", Module);
            using var stream = new MemoryStream(bytes, writable: false);
            using var reference = new DotNetStreamReference(stream, leaveOpen: true);
            await module.InvokeVoidAsync("download", fileName, contentType, reference);
            return FileSaveResult.Saved();
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException)
        {
            return FileSaveResult.Failed($"The browser could not download the file ({ex.Message}).");
        }
    }

    public Task<PickedFile?> PickAsync() =>
        throw new NotSupportedException("The browser chooses the file through an input element on the page.");
}

public static class BrowserFileExchangeExtensions
{
    /// <summary>Registers the browser's <see cref="IFileExchange"/> (one per circuit).</summary>
    public static IServiceCollection AddBrowserFileExchange(this IServiceCollection services)
    {
        services.TryAddScoped<IFileExchange, BrowserFileExchange>();
        return services;
    }
}
