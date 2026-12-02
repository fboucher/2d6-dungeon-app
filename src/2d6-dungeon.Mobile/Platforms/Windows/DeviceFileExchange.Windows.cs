using c5m._2d6Dungeon.UI.Files;

namespace c5m._2d6Dungeon.Mobile.Files;

// The Windows target is for local debugging only: it can import, and says so when asked to export.
public sealed partial class DeviceFileExchange
{
    private static Task<FileSaveResult> SaveToDeviceAsync(string fileName, string contentType, byte[] bytes) =>
        Task.FromResult(NotSupported("Windows"));
}
