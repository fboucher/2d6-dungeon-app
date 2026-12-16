using c5m._2d6Dungeon.UI.Files;

namespace c5m._2d6Dungeon.Mobile.Files;

/// <summary>
/// Saves and imports files with the system dialogs of the device. The player chooses a file for an import
/// through MAUI's <see cref="FilePicker"/>; the save dialog is platform code in Platforms/.
/// </summary>
public sealed partial class DeviceFileExchange : IFileExchange
{
    /// <summary>The picker is opened from code, so the pages show a button and no browser file input.</summary>
    public bool CanPickFromCode => true;

    public Task<FileSaveResult> SaveAsync(string fileName, string contentType, byte[] bytes) =>
        SaveToDeviceAsync(fileName, contentType, bytes);

    /// <summary>
    /// Any file type can be chosen: Android providers report .json files as text, octet-stream or nothing,
    /// so the content is what is validated, never the type.
    /// </summary>
    public async Task<PickedFile?> PickAsync()
    {
        var file = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Choose a save file" });
        if (file is null)
        {
            return null;
        }

        // The size is only known once the file is opened. The reader stops at its own size limit anyway.
        long length;
        await using (var stream = await file.OpenReadAsync())
        {
            length = stream.CanSeek ? stream.Length : 0;
        }

        return new PickedFile(file.FileName, length, _ => file.OpenReadAsync());
    }

    private static FileSaveResult NotSupported(string platform) =>
        FileSaveResult.Failed($"Exporting saves is not supported on {platform}. Use the Android app.");
}
