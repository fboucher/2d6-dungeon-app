namespace c5m._2d6Dungeon;

/// <summary>
/// A save file cannot be read, or an export cannot be built. The message is ready to show to the player.
/// For a file being imported it ends with "Nothing was imported."
/// </summary>
public class SaveFileException : Exception
{
    public SaveFileException(string message) : base(message)
    {
    }

    public SaveFileException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
