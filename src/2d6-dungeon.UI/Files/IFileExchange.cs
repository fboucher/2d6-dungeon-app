namespace c5m._2d6Dungeon.UI.Files;

/// <summary>How a <see cref="IFileExchange.SaveAsync"/> ended.</summary>
public enum FileSaveOutcome
{
    /// <summary>The host handed the file over (written, or sent to the browser's downloads).</summary>
    Saved,

    /// <summary>The player closed the save dialog. Not an error.</summary>
    Cancelled,

    /// <summary>The file could not be saved; <see cref="FileSaveResult.Reason"/> says why.</summary>
    Failed,
}

/// <summary>The result of saving a file. <see cref="Reason"/> is ready to show to the player.</summary>
public sealed record FileSaveResult(FileSaveOutcome Outcome, string Reason = "")
{
    public static FileSaveResult Saved() => new(FileSaveOutcome.Saved);

    public static FileSaveResult Cancelled() => new(FileSaveOutcome.Cancelled);

    public static FileSaveResult Failed(string reason) => new(FileSaveOutcome.Failed, reason);
}

/// <summary>
/// Moves save files between the app and the player's device. The web host downloads and uploads through the
/// browser, the MAUI host uses the system dialogs. The library holds no host code (docs/adr/0002).
/// </summary>
public interface IFileExchange
{
    /// <summary>
    /// True when <see cref="PickAsync"/> can open a file chooser from code (MAUI). False in the browser, where
    /// only a click of the player on a real file input may open it, so the page shows an input instead.
    /// </summary>
    bool CanPickFromCode { get; }

    /// <summary>Gives the file to the player: a download in the browser, a save dialog on a device.</summary>
    Task<FileSaveResult> SaveAsync(string fileName, string contentType, byte[] bytes);

    /// <summary>Lets the player choose a file. Null when they cancel. Only when <see cref="CanPickFromCode"/> is true.</summary>
    /// <exception cref="NotSupportedException"><see cref="CanPickFromCode"/> is false.</exception>
    Task<PickedFile?> PickAsync();
}
