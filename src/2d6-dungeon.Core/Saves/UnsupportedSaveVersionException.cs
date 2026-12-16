namespace c5m._2d6Dungeon;

/// <summary>
/// A save was written in a newer format than this build understands. It is rejected and left untouched.
/// </summary>
public class UnsupportedSaveVersionException : Exception
{
    public int SaveVersion { get; }
    public int SupportedVersion { get; }

    public UnsupportedSaveVersionException(int saveVersion, int supportedVersion)
        : this(saveVersion, supportedVersion,
            $"This save uses format version {saveVersion}, but this version of the app reads up to version {supportedVersion}. Update the app to open it. The save has not been changed.")
    {
    }

    /// <summary>For another newer-version refusal that the UI should report the same way.</summary>
    protected UnsupportedSaveVersionException(int saveVersion, int supportedVersion, string message)
        : base(message)
    {
        SaveVersion = saveVersion;
        SupportedVersion = supportedVersion;
    }
}
