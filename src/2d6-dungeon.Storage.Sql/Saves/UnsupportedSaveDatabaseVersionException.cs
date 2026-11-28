namespace c5m._2d6Dungeon;

/// <summary>
/// The save database was created by a newer version of the app. Nothing is written to it. It derives from
/// <see cref="UnsupportedSaveVersionException"/>, so the UI handles it like a newer save.
/// </summary>
public sealed class UnsupportedSaveDatabaseVersionException : UnsupportedSaveVersionException
{
    public UnsupportedSaveDatabaseVersionException(int databaseVersion, int supportedVersion)
        : base(databaseVersion, supportedVersion,
            $"The saved games use storage version {databaseVersion}, but this version of the app reads up to version {supportedVersion}. Update the app to open them. The saved games have not been changed.")
    {
    }
}
